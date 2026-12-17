using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using System.Security;
using System.Threading;
using System.Web.Script.Serialization;

// NRForge.dll, Ver03-010 (method B1) - NIGHTREIGN Boss Arena Extended (offline mod).
// Loaded only inside nightreign.exe by NRForgeHost.dll (the ME3 native initializer).
//
// What it does: when the mod's own talk script asks for a weapon or a relic, this DLL writes the
// chosen effects into one of the mod's own FIXED item rows that ship in mod/regulation.bin
// (398 weapon rows, one per weapon; 24 relic rows, one per colour / normal or deep / effect count),
// just before the talk script gives the item. The game stores the effects of every item the player
// owns in the save, so an item keeps its effects when the same row is written again later (gate test
// G1a, 2026-12-08). Nothing is recorded or restored by this DLL.
//
// How the request block is found (method B1, new in Ver03-010):
//  - The request block is 40 bytes of the mod's own event flags 12007600-12007919. At every load the
//    mod's common event 12007967 writes an 8-byte start and an 8-byte end marker into it and clears
//    the "ready" bit; common event 12007966 then turns a heartbeat bit on and off every 30 frames.
//  - Until it is connected, this DLL searches all of its own process's private read-write memory (one
//    pass, about 14 GB in the game) for blocks with both markers (and, the first time, for the two row
//    banks), then watches each block found for 3 s: only a block whose heartbeat changes is the live
//    one. It connects only when exactly one live block exists. A search that finds none is repeated
//    after 10, 15, 20 and then every 30 s (only while not connected, for example on the title screen;
//    never while connected).
//    The search reads memory as aligned 4-byte words through a 64 KB filter table and compares only the
//    few words that can belong to a marker or a bank start with the whole pattern, in place (OwnData.Scan;
//    about 5 times faster than the byte search of Ver03-009, same results at every byte alignment).
//  - While connected, it reads only that block (24 bytes between the markers, which are compared in
//    place) every 0.2 s, sets the ready bit (the talk script shows "not ready yet" without it, at once
//    instead of after 20 s), and answers requests. No whole search for the block runs while connected,
//    also not for a request: the row banks found by the first search are re-checked in place (rows
//    compared with their shipped bytes) before each write. Only when a bank copy fails that check is
//    that bank searched once more (a whole-memory search for the bank alone; rare).
//  - When the markers disappear, or the heartbeat stops for 25 s (for example after returning to the
//    title), it disconnects and searches again; the old place is still watched (40 bytes once a second,
//    read only), so it reconnects without a search when markers and heartbeat come back there (for
//    example after a loading screen, if the game keeps its flags at the same address).
//  - A copy of a block with both markers is never assembled in this process (Ver03-008 finding S-12):
//    markers are compared in place and only the bytes between them are copied.
// Written bytes: at most 24 bytes of the target row in every valid copy of its bank, namely the effect /
// curse / spell tables (Writable below); in the request block the reply byte (27) and bytes 28-29 (slot
// bits 0-13, the unused bit 14 = flag 12007838 written as 0, and the ready bit). Every store into the
// request block follows a check of both markers in place within the same step. A row is
// written only when every other byte of every fixed row in that bank still equals its shipped value
// (data/fixed-Sandbox.json), and only with values from the allowed list (Allowed below). Each write is
// read back.
// Files: reads data/catalog.json and data/fixed-Sandbox.json of this package. Writes no file.
// No network, no registry, no other process. Imported Windows API: kernel32!VirtualQuery only
// (the development edition adds four user32 window functions for its map preview and diagnostic panel).
namespace NRForge {
public class Effect {public int id; public int[] weaponCategories;}
public class Weapon {public int id,category;public int @fixed;public bool[] locks;public int[] native;}
public class Spell {public int id,category;public bool available;}
public class Catalog {public int[] relicCandidates;public Effect[] effects;public Weapon[] weapons;public Spell[] spells;}
public class FixedRow {public int weapon,deep,color,size,slot;public int[] row;}
public class FixedBank {public int capacity;public int[] head,tail;public FixedRow[] rows;}
public class FixedRows {public int version;public FixedBank weapon,relic;}
public static class Session {
 internal const int Size=48;
 // Byte ranges [start,end) of a fixed row that may be written. Weapon (EquipParamCustomWeapon):
 // attachEffectTableId_1-3 and magicTableId_1-2. Relic (EquipParamAntique): attachEffectTableId_1-3
 // and attachEffectTableId_curse1-3. Every other byte must keep its shipped value.
 internal static readonly int[][] Writable={new[]{12,24,28,36},new[]{16,28,32,44}};
 // Reply codes in byte 27 of the request block (talk flags 12007816-12007823):
 // 1 ready, 2 failed, 8 accepted (weapon), 10 = 8|2 weapon and spell not compatible.
 internal const int Ready=1, Failed=2, Accepted=8, SpellMismatch=10;
 // Request block layout (bit i of byte k = flag 12007600+8k+i; the game may keep the bits of a byte
 // in the reverse order, which is handled by Flip): 0-7 start marker, 8-25 selection, 26 request
 // (bits 0-2) and heartbeat (bit 7, flag 12007815), 27 reply, 28-29 slot (bits 0-13) and ready
 // (byte 29 bit 7, flag 12007839), 30-31 map page (development edition), 32-39 end marker.
 internal const int RequestByte=26, ReplyByte=27, SlotLowByte=28, SlotHighByte=29;
 internal const int RequestMask=0x07, HeartbeatMask=0x80, ReadyMask=0x80, SlotHighMask=0x3F;
 // Timing. The talk script waits up to 1200 frames (about 20 s) for a reply.
 internal static int PollMs=200, IdleMs=250, SettleMs=50, ProbeMs=3000, ProbeStepMs=100, ProbeBeats=2, WatchMs=1000;
 internal static TimeSpan StallAfter=TimeSpan.FromSeconds(10), LostAfter=TimeSpan.FromSeconds(25), FirstSearch=TimeSpan.FromSeconds(15);
 internal static TimeSpan[] Retry={TimeSpan.FromSeconds(10),TimeSpan.FromSeconds(15),TimeSpan.FromSeconds(20),TimeSpan.FromSeconds(30)};
 internal const int MaxCandidates=256;
 static readonly string Root=Path.GetDirectoryName(typeof(Session).Assembly.Location);
 static readonly JavaScriptSerializer Json=new JavaScriptSerializer{MaxJsonLength=16777216};
 // Start marker (bytes 0-7) and end marker (bytes 8-15) in one array, so that they are never 32 bytes
 // apart in this process's memory.
 static readonly byte[] Marks={0x9e,0xad,0x3c,0x76,0xdb,0x11,0xae,0x51,0x93,0xe4,0x62,0x17,0xb5,0x49,0x8a,0xf2};
 static readonly byte[] MarksFlipped=Flipped(Marks);
 static Catalog cat;
 static FixedBank[] fixedBanks;
 static byte[][] bankHead, bankTail;
 static Dictionary<int,FixedRow> weaponRows;
 static Dictionary<int,FixedRow> relicRows;
 // Valid copies of the two row banks (null: not found yet).
 static long[][] banks=new long[2][];
 static bool banksSearched;
 // The connected block, and the block watched after it went quiet (0: none).
 static long box, watch;
 static bool boxFlipped, watchFlipped;
 static int lastHeartbeat=-1, watchHeartbeat=-1;
 static DateTime lastBeat, nextSearch, nextWatch;
 static int fruitless;
 static int running;
 // Counters (read by the off-game tests and the development edition's diagnostic panel).
 internal static int Searches, Connects, Losses, Requests, Replies, BankSearches;
 internal static long LastSearchMs=-1, LongestSearchMs=-1, LastSearchBytes, LastReplyMs=-1, LongestReplyMs=-1;
 internal struct Box{public long At;public bool Flipped;public Box(long at,bool flipped){At=at;Flipped=flipped;}}
 internal sealed class Rejected:Exception{internal readonly int Status;internal Rejected(int status,string message):base(message){Status=status;}}

 public static void Start(){
  if(Interlocked.Exchange(ref running,1)!=0)return;
  if(!Process.GetCurrentProcess().ProcessName.Equals("nightreign",StringComparison.OrdinalIgnoreCase))return;
  new Thread(Worker){IsBackground=true,Name="NRForge fixed item rows"}.Start();
 }
 static void Worker(){
  Note.WorkerStarted();
  try{
   Load();
   Note.Loaded(cat.weapons.Length,weaponRows.Count,relicRows.Count);
   nextSearch=DateTime.UtcNow+FirstSearch;
   while(true){
    try{Tick();}catch(Exception e){Note.TickFailed(e);HideMap();if(box!=0)Lose("error",true);Thread.Sleep(3000);}
    Thread.Sleep(box!=0?(Bound()?120:PollMs):IdleMs);
   }
  }catch(Exception e){Note.WorkerStopped(e);HideMap();}
 }
 static string Data(string file){return File.ReadAllText(Path.Combine(Root,"data",file));}

 // ---- data ---------------------------------------------------------------------------------
 internal static void Load(){
  var c=Json.Deserialize<Catalog>(Data("catalog.json"));
  var f=Json.Deserialize<FixedRows>(Data("fixed-Sandbox.json"));
  if(c==null||c.weapons==null||c.effects==null||c.spells==null||c.relicCandidates==null)throw new InvalidDataException("catalog");
  if(f==null||f.version!=1||f.weapon==null||f.relic==null)throw new InvalidDataException("fixed rows");
  var weapons=new Dictionary<int,FixedRow>();var relics=new Dictionary<int,FixedRow>();
  var banksData=new[]{f.weapon,f.relic};
  for(int k=0;k<2;k++){
   var b=banksData[k];
   if(b.capacity<1||b.capacity>(k==0?16384:2048)||b.head==null||b.head.Length!=12||b.tail==null||b.tail.Length!=12||b.rows==null)throw new InvalidDataException("fixed bank");
   var slots=new HashSet<int>();
   foreach(var x in b.rows){
    if(x==null||x.row==null||x.row.Length!=12||x.slot<0||x.slot>=b.capacity||!slots.Add(x.slot))throw new InvalidDataException("fixed row");
    if(k==0){if(x.weapon<1||x.weapon>c.weapons.Length||weapons.ContainsKey(x.weapon))throw new InvalidDataException("fixed weapon row");weapons[x.weapon]=x;}
    else{if(x.deep<0||x.deep>1||x.color<0||x.color>3||x.size<0||x.size>2)throw new InvalidDataException("fixed relic row");
     int key=RelicKey(x.deep,x.color,x.size);if(relics.ContainsKey(key))throw new InvalidDataException("fixed relic row");relics[key]=x;}
   }
  }
  if(weapons.Count!=c.weapons.Length||relics.Count!=24)throw new InvalidDataException("fixed row count");
  // The slot is returned in 14 bits (bytes 28-29 bits 0-13).
  if(weapons.Values.Concat(relics.Values).Any(x=>x.slot>=16384))throw new InvalidDataException("fixed slot");
  cat=c;fixedBanks=banksData;weaponRows=weapons;relicRows=relics;
  bankHead=new[]{Bytes(f.weapon.head),Bytes(f.relic.head)};
  bankTail=new[]{Bytes(f.weapon.tail),Bytes(f.relic.tail)};
  banks=new long[2][];banksSearched=false;
 }
 static int RelicKey(int deep,int color,int size){return deep*12+color*3+size;}
 static byte[] Bytes(int[] v){var b=new byte[v.Length*4];Buffer.BlockCopy(v,0,b,0,b.Length);return b;}
 static int I32(byte[] b,int off){return BitConverter.ToInt32(b,off);}
 static void Put(byte[] a,int off,int v){Buffer.BlockCopy(BitConverter.GetBytes(v),0,a,off,4);}
 static int Bits(byte[] b,int start,int count){int n=0;for(int i=0;i<count;i++)n|=((b[(start+i)/8]>>((start+i)%8))&1)<<i;return n;}
 static byte Flip(byte b){int n=0;for(int i=0;i<8;i++)n=n*2+((b>>i)&1);return (byte)n;}
 static byte[] Flipped(byte[] s){var r=new byte[s.Length];for(int i=0;i<s.Length;i++)r[i]=Flip(s[i]);return r;}
 internal static bool SameStatic(byte[] a,byte[] b,int kind){
  var w=Writable[kind];
  for(int i=0;i<Size;i++){
   bool field=false;for(int j=0;j<w.Length;j+=2)if(i>=w[j]&&i<w[j+1])field=true;
   if(!field&&a[i]!=b[i])return false;
  }
  return true;
 }

 // ---- the row for a selection (same values as the Ver03-008_01 encoder) -------------------------
 // s: the request block (positions 8-31 used). Returns the full row: the shipped fixed row with the
 // effect / spell fields set.
 internal static byte[] Compute(byte[] s,int kind,out FixedRow target){
  if(kind==0){
   int w=Bits(s,172,12);
   if(w<1||w>cat.weapons.Length)throw new Rejected(Failed,"Select a weapon");
   var weapon=cat.weapons[w-1];target=weaponRows[w];var row=Bytes(target.row);
   bool caster=weapon.category==57||weapon.category==61;
   // Spells are checked first, as in Ver03-008_01 (reply 10 before any effect check).
   for(int i=0;i<2;i++){
    int pick=Bits(s,184+8*i,8);
    if(pick!=0&&(pick>cat.spells.Length||!cat.spells[pick-1].available||weapon.category!=(cat.spells[pick-1].category==0?57:61)))throw new Rejected(SpellMismatch,"Incompatible spell");
   }
   for(int i=0;i<3;i++){
    int fx=Bits(s,64+12*i,12);
    if(fx>cat.effects.Length||(fx!=0&&!cat.effects[fx-1].weaponCategories.Any(k=>i==2?k==3:k<3)))throw new Rejected(Failed,"Invalid weapon effect");
    // A weapon with its own unique effect keeps that effect in the first slot.
    Put(row,12+4*i,(fx==0||(i==0&&weapon.@fixed>0))?-1:920000000+fx);
   }
   for(int i=0;i<2;i++){
    int pick=Bits(s,184+8*i,8);
    if(!caster)continue;
    if(pick==0||weapon.locks[i]){if(weapon.native[i]>0)Put(row,28+4*i,921000000+weapon.native[i]);continue;}
    Put(row,28+4*i,921000000+pick);
   }
   return row;
  }
  int deep=Bits(s,200,1),color=Bits(s,201,2);
  var e=new int[6];for(int i=0;i<6;i++)e[i]=i<3||deep==1?Bits(s,100+12*i,12):0;
  if(e.All(x=>x==0)||e.Any(x=>x!=0&&!cat.relicCandidates.Contains(x)))throw new Rejected(Failed,"Empty or retired relic effect");
  int size=Math.Min(2,e.Count(x=>x!=0)-1);
  target=relicRows[RelicKey(deep,color,size)];var r=Bytes(target.row);
  for(int i=0;i<6;i++)Put(r,i<3?16+4*i:32+4*(i-3),e[i]==0?-1:(i==0?920000000:922000000+i*4096)+e[i]);
  return r;
 }
 // The allowed values of the writable fields. Anything else is never written.
 internal static bool Allowed(byte[] row,int kind,FixedRow target){
  if(!SameStatic(row,Bytes(target.row),kind))return false;
  if(kind==0){
   for(int i=0;i<3;i++){int v=I32(row,12+4*i);if(v!=-1&&(v<=920000000||v>920000000+cat.effects.Length))return false;}
   for(int i=0;i<2;i++){int v=I32(row,28+4*i);if(v!=-1&&v!=target.row[7+i]&&(v<=921000000||v>921000000+cat.spells.Length))return false;}
   return true;
  }
  for(int i=0;i<6;i++){
   int v=I32(row,i<3?16+4*i:32+4*(i-3)),b=i==0?920000000:922000000+i*4096;
   if(v!=-1&&!cat.relicCandidates.Contains(v-b))return false;
  }
  return true;
 }
 // Off-game check (build and tests): what this DLL would write for a selection. Writes nothing.
 // Returns {status, slot, row}. settings: at least the 26 selection bytes of a request block.
 public static object[] TestRow(byte[] settings,int kind){
  if(cat==null)Load();
  var s=new byte[40];Buffer.BlockCopy(settings,0,s,0,Math.Min(settings.Length,32));
  for(int i=0;i<8;i++)s[i]=0;
  try{FixedRow t;var row=Compute(s,kind,out t);if(!Allowed(row,kind,t))return new object[]{Failed,0,null};return new object[]{Ready,t.slot,row};}
  catch(Rejected r){return new object[]{r.Status,0,null};}
 }

 // ---- the request block ----------------------------------------------------------------------
 // Reads bytes 8-31 of a block after checking both markers in place. The 40-byte result keeps the
 // block's positions but never holds the markers (positions 0-7 and 32-39 stay zero). The heartbeat
 // and ready bits are returned separately and removed from the result, so that the result changes
 // only when the talk script writes a new request.
 internal static byte[] ReadBody(long at,bool flipped,out int beat,out bool ready){
  beat=-1;ready=false;
  var m=flipped?MarksFlipped:Marks;
  if(!OwnData.Same(at,m,0,8)||!OwnData.Same(at+32,m,8,8))return null;
  var part=OwnData.Read(at+8,24);if(part==null)return null;
  var s=new byte[40];for(int i=0;i<24;i++)s[8+i]=flipped?Flip(part[i]):part[i];
  beat=s[RequestByte]&HeartbeatMask;ready=(s[SlotHighByte]&ReadyMask)!=0;
  s[RequestByte]&=RequestMask;s[SlotHighByte]&=SlotHighMask;
  return s;
 }
 internal static byte[] ReadBody(long at,bool flipped){int beat;bool ready;return ReadBody(at,flipped,out beat,out ready);}
 static void StoreByte(long at,int value,bool flipped){OwnData.Store(at,new[]{flipped?Flip((byte)value):(byte)value});}

 internal static void Tick(){
  var now=DateTime.UtcNow;
  if(box!=0){Connected(now);return;}
  if(watch!=0&&now>=nextWatch&&Revived(now))return;
  if(now>=nextSearch)Search();
 }
 // ---- connected: the 24 bytes between the markers, every 0.2 s ---------------------------------
 static void Connected(DateTime now){
  int beat;bool ready;
  var b=ReadBody(box,boxFlipped,out beat,out ready);
  if(b==null){Lose("the markers are gone",false);return;}
  if(beat!=lastHeartbeat){lastHeartbeat=beat;lastBeat=now;}
  var quiet=now-lastBeat;
  if(quiet>=LostAfter){Lose("no heartbeat for "+(int)quiet.TotalSeconds+" s",true);return;}
  if(quiet>=StallAfter){Note.Stalled((int)quiet.TotalSeconds);HideMap();return;}
  // The banks are searched before the ready bit is set, so that the first request is answered at once.
  // (The first whole search always includes the banks, so this runs only after the banks were reset.
  // The block is read again at the next poll, so nothing is written after this search without a new
  // marker check.)
  if(!banksSearched){SearchBanks();return;}
  if(!ready){
   try{StoreByte(box+SlotHighByte,(b[SlotHighByte]&SlotHighMask)|ReadyMask,boxFlipped);Note.ReadySet();}
   catch(IOException){Note.Event("ready bit not written (retry)");}
   return;
  }
  int request=b[RequestByte];
  if((request==1||request==2)&&b[ReplyByte]==0){HideMap();Answer(b);return;}
#if !NR_PUBLIC
  if(request==4){
   if(mapBox!=box||mapFlipped!=boxFlipped){mapBox=box;mapFlipped=boxFlipped;}
   ReadMapPage(b);return;
  }
#endif
  HideMap();
 }
 static void Answer(byte[] first){
  // The talk script writes a request in one frame; read it again a moment later to see a finished request.
  var clock=Stopwatch.StartNew();
  Requests++;Note.Request(box,boxFlipped,first[RequestByte]);
  Thread.Sleep(SettleMs);
  var body=ReadBody(box,boxFlipped);
  if(body==null||!first.SequenceEqual(body)||(body[RequestByte]!=1&&body[RequestByte]!=2)||body[ReplyByte]!=0){Note.Step("not answered: the request changed between the two reads");return;}
  Note.Step("read twice: OK");
  Handle(box,boxFlipped,body,clock);
 }
 static void Handle(long at,bool flipped,byte[] body,Stopwatch clock){
  int kind=body[RequestByte]-1,status=Failed,slot=0;
  try{
   if(kind==0){StoreByte(at+ReplyByte,Accepted,flipped);body[ReplyByte]=Accepted;}
   FixedRow target;var row=Compute(body,kind,out target);
   if(!Allowed(row,kind,target))throw new Rejected(Failed,"Value outside the allowed list");
   Note.Step("row computed: slot "+target.slot);
   var dest=Targets(kind,target.slot);
   if(dest.Count==0)throw new Rejected(Failed,"Fixed row not found");
   Note.Step("bank checked: "+dest.Count+" cop"+(dest.Count==1?"y":"ies"));
   foreach(long p in dest)WriteRow(p,row,kind);
   Note.Step("row written and read back");
   status=Ready;slot=target.slot;
  }catch(Rejected r){status=r.Status;slot=0;Note.Step("rejected: reply "+r.Status+" ("+r.Message+")");}
  catch(Exception e){status=Failed;slot=0;banks[kind]=null;Note.Step("error: "+e.GetType().Name);}
  bool replied=Reply(at,flipped,body,slot,status);
  long ms=clock.ElapsedMilliseconds;
  if(replied){Replies++;LastReplyMs=ms;if(ms>LongestReplyMs)LongestReplyMs=ms;}
  Note.Replied(replied,status,slot,ms);
 }
 static bool Reply(long at,bool flipped,byte[] body,int slot,int status){
  var now=ReadBody(at,flipped);
  // The talk script may have started another request meanwhile (for example after its timeout).
  if(now==null)return false;
  for(int i=8;i<28;i++)if(now[i]!=body[i])return false;
  StoreByte(at+SlotLowByte,slot&255,flipped);
  StoreByte(at+SlotHighByte,((slot>>8)&SlotHighMask)|ReadyMask,flipped);
  StoreByte(at+ReplyByte,status,flipped);
  return true;
 }

 // ---- not connected ----------------------------------------------------------------------------
 // The old place is always watched afterwards (40 bytes once a second, read-only): the game may keep its
 // event flags at the same address after a loading screen or a return to the title. keepWatching false
 // (the markers are already gone) only means that any heartbeat seen there later counts as a change.
 static void Lose(string why,bool keepWatching){
  Losses++;Note.Lost(box,why);HideMap();
  watch=box;watchFlipped=boxFlipped;watchHeartbeat=keepWatching?lastHeartbeat:-1;nextWatch=DateTime.UtcNow;
  box=0;lastHeartbeat=-1;
  fruitless=0;nextSearch=DateTime.UtcNow;
 }
 static void Connect(Box b,string how){
  box=b.At;boxFlipped=b.Flipped;watch=0;lastHeartbeat=-1;lastBeat=DateTime.UtcNow;fruitless=0;
  Connects++;Note.Connected(b.At,b.Flipped,how,OwnData.RegionOf(b.At));
 }
 // The old place of the block: when both markers are there and its heartbeat moves again, it is checked
 // like a found block (Probe: markers kept and 2 heartbeat changes within 3 s). Until then nothing is
 // written there. A search that connects elsewhere ends the watch (Connect).
 static bool Revived(DateTime now){
  nextWatch=now.AddMilliseconds(WatchMs);
  int beat;bool ready;
  if(ReadBody(watch,watchFlipped,out beat,out ready)==null){watchHeartbeat=-1;return false;}
  if(beat==watchHeartbeat)return false;
  var live=Probe(new List<Box>{new Box(watch,watchFlipped)});
  if(live.Count==1){Connect(live[0],"heartbeat back at the same place");return true;}
  watchHeartbeat=beat;return false;
 }
 // The whole search: one pass over this process's private read-write memory for blocks with both
 // markers (both bit orders) and, while not found yet, the two row banks. Then the live block.
 static void Search(){
  var patterns=new List<OwnData.Pattern>{MarkerPattern(false),MarkerPattern(true)};
  bool withBanks=banks[0]==null||banks[1]==null;
  if(withBanks){patterns.Add(BankPattern(0));patterns.Add(BankPattern(1));}
  Note.SearchBegin(withBanks);
  var priority=Thread.CurrentThread.Priority;
  OwnData.ScanStats st;
  try{Thread.CurrentThread.Priority=ThreadPriority.BelowNormal;st=OwnData.Scan(patterns.ToArray());}
  finally{Thread.CurrentThread.Priority=priority;}
  Searches++;LastSearchMs=st.Ms;LastSearchBytes=st.Bytes;if(st.Ms>LongestSearchMs)LongestSearchMs=st.Ms;
  if(withBanks){for(int k=0;k<2;k++)if(banks[k]==null)banks[k]=ValidBanks(k,patterns[2+k].Hits);banksSearched=true;}
  var found=patterns[0].Hits.Distinct().Select(p=>new Box(p,false)).Concat(patterns[1].Hits.Distinct().Select(p=>new Box(p,true))).ToList();
  List<Box> live=found.Count>MaxCandidates?new List<Box>():Probe(found);
  Note.SearchEnd(st,patterns[0].Hits.Count,patterns[1].Hits.Count,live.Count,withBanks,banks[0]==null?-1:banks[0].Length,banks[1]==null?-1:banks[1].Length);
  if(live.Count==1){Connect(live[0],"search");return;}
  fruitless++;nextSearch=DateTime.UtcNow+Retry[Math.Min(fruitless-1,Retry.Length-1)];
 }
 static OwnData.Pattern MarkerPattern(bool flipped){var m=flipped?MarksFlipped:Marks;return new OwnData.Pattern(m,0,8,32,m,8,8);}
 static OwnData.Pattern BankPattern(int kind){return new OwnData.Pattern(bankHead[kind],0,Size,Size*(fixedBanks[kind].capacity+1),bankTail[kind],0,Size);}
 static long[] ValidBanks(int kind,List<long> hits){var v=hits.Distinct().Where(h=>BankValid(kind,h)).ToArray();return v.Length==0?null:v;}
 static void SearchBanks(){
  var patterns=new[]{BankPattern(0),BankPattern(1)};
  Note.SearchBegin(true);
  var st=OwnData.Scan(patterns);
  BankSearches++;
  for(int k=0;k<2;k++)banks[k]=ValidBanks(k,patterns[k].Hits);
  banksSearched=true;
  Note.BanksSearched(st,banks[0]==null?0:banks[0].Length,banks[1]==null?0:banks[1].Length);
 }
 // Watches every candidate for ProbeMs: live = both markers stay and the heartbeat changes at least
 // ProbeBeats times. Stops early when every remaining candidate is live.
 internal static List<Box> Probe(List<Box> found){
  int n=found.Count;var last=new int[n];var beats=new int[n];var ok=new bool[n];
  for(int i=0;i<n;i++){int beat;bool ready;ok[i]=ReadBody(found[i].At,found[i].Flipped,out beat,out ready)!=null;last[i]=beat;}
  for(int t=0;t<ProbeMs&&n>0;t+=ProbeStepMs){
   if(Enumerable.Range(0,n).All(i=>!ok[i]||beats[i]>=ProbeBeats))break;
   Thread.Sleep(ProbeStepMs);
   for(int i=0;i<n;i++){
    if(!ok[i])continue;int beat;bool ready;
    if(ReadBody(found[i].At,found[i].Flipped,out beat,out ready)==null){ok[i]=false;continue;}
    if(beat!=last[i]){beats[i]++;last[i]=beat;}
   }
  }
  var live=new List<Box>();for(int i=0;i<n;i++)if(ok[i]&&beats[i]>=ProbeBeats)live.Add(found[i]);
  return live;
 }

 // ---- the mod's row banks --------------------------------------------------------------------
 // A bank is the run of rows from the mod's start row to its end row (EquipParamCustomWeapon
 // 220699999-220714784, EquipParamAntique 8199999-8202048) as laid out in memory. It is used only
 // when its start and end rows are in place and every fixed row still has its shipped static bytes
 // (checked in place before every write). Every valid copy is written. When a copy is no longer
 // valid, that bank is searched once more (a whole search, only in this rare case).
 static List<long> Targets(int kind,int slot){
  for(int attempt=0;attempt<2;attempt++){
   var b=banks[kind];
   if(b!=null&&b.Length>0&&b.All(h=>BankValid(kind,h)))return b.Select(h=>h+Size*(1L+slot)).ToList();
   if(attempt==1)break;
   var p=BankPattern(kind);
   Note.Step((kind==0?"weapon":"relic")+" bank not valid: searching it again");
   var st=OwnData.Scan(new[]{p});BankSearches++;
   banks[kind]=ValidBanks(kind,p.Hits);
   Note.Step("bank search "+st.Ms+" ms: "+(banks[kind]==null?0:banks[kind].Length)+" valid");
  }
  return new List<long>();
 }
 internal static bool BankValid(int kind,long head){
  var h=OwnData.Read(head,Size);var t=OwnData.Read(head+Size*(fixedBanks[kind].capacity+1L),Size);
  if(h==null||t==null||!h.SequenceEqual(bankHead[kind])||!t.SequenceEqual(bankTail[kind]))return false;
  foreach(var x in fixedBanks[kind].rows){
   var m=OwnData.Read(head+Size*(1L+x.slot),Size);
   if(m==null||!SameStatic(m,Bytes(x.row),kind))return false;
  }
  return true;
 }
 static void WriteRow(long at,byte[] row,int kind){
  var w=Writable[kind];
  for(int i=0;i<w.Length;i+=2){var part=new byte[w[i+1]-w[i]];Buffer.BlockCopy(row,w[i],part,0,part.Length);OwnData.Store(at+w[i],part);}
 }

 // ---- map preview of the MAP ID menu (development edition only) ---------------------------------
#if NR_PUBLIC
 static bool Bound(){return false;}
 static void HideMap(){}
#else
 static long mapBox;
 static bool mapFlipped;
 static byte challenge;
 static int unanswered;
 static long challengedBox;
 static bool challengedOrder;
 static bool Bound(){return mapBox!=0;}
 static void HideMap(){challenge=0;unanswered=0;challengedBox=0;mapBox=0;Preview.UpdateSelection(-1);}
 static void ReadMapPage(byte[] settings){
  var ext=OwnData.Read(mapBox+40,3);
  if(ext==null){HideMap();return;}
  if(mapFlipped)ext=Flipped(ext);
  int serial=Bits(ext,9,10);
  if(serial>520){HideMap();return;}
  bool fresh=challenge!=0&&challengedBox==mapBox&&challengedOrder==mapFlipped&&settings[30]==challenge&&settings[31]==challenge;
  if(!fresh&&challenge!=0&&challengedBox==mapBox&&challengedOrder==mapFlipped&&settings[30]==challenge){
   Preview.UpdateSelection(-1);
   if(++unanswered>=16)HideMap();
   return;
  }
  unanswered=0;
  var current=ReadBody(mapBox,mapFlipped);
  if(current==null||!current.SequenceEqual(settings)){HideMap();return;}
  // Never accept a response already present at discovery or from the previous poll.
  int next=settings[30]%255+1;
  if(next==settings[31])next=next%255+1;
  challenge=(byte)next;challengedBox=mapBox;challengedOrder=mapFlipped;
  StoreByte(mapBox+30,challenge,mapFlipped);
  Preview.UpdateSelection(fresh?serial:-1);
 }
#endif

 // In-process access only (since Ver03-008). This class holds no process handle and imports no
 // cross-process memory API: every read and write is an ordinary copy inside the current
 // nightreign.exe process (the one ME3 loaded this DLL into). Before each copy the address range
 // is checked against this process's own region map (VirtualQuery):
 //  - reads need committed, readable, non-guard pages;
 //  - writes (and the searches) need committed PAGE_READWRITE pages of this process's own private
 //    memory (MEM_PRIVATE). Code, image sections, read-only pages and mapped views are never
 //    written, and page protection is never changed.
 // A page released by the game between the check and the copy makes that copy fail (any exception
 // of the copy is caught here) instead of terminating the game.
 internal static class OwnData{
  [StructLayout(LayoutKind.Sequential)]struct Region{public IntPtr Base,Allocation;public uint AllocationProtect;public ushort Partition;public UIntPtr Size;public uint State,Protect,Type;}
  const uint Commit=0x1000, GuardOrNoCache=0x100|0x200|0x400, ReadWrite=0x04, Private=0x20000;
  [DllImport("kernel32")]static extern UIntPtr VirtualQuery(IntPtr a,out Region r,UIntPtr size);
  static bool Query(long at,out Region r){return VirtualQuery(new IntPtr(at),out r,(UIntPtr)Marshal.SizeOf(typeof(Region)))!=UIntPtr.Zero;}
  static bool Readable(uint protect){
   if((protect&GuardOrNoCache)!=0)return false;
   switch(protect){case 0x02:case 0x04:case 0x08:case 0x20:case 0x40:case 0x80:return true;default:return false;}
  }
  static bool Writable(Region r){return r.State==Commit&&r.Protect==ReadWrite&&r.Type==Private;}
  // True when [addr, addr+n) lies in committed regions of this process that allow the access.
  internal static bool Covered(long addr,int n,bool write){
   if(addr<=0||n<=0)return false;
   long end=addr+n;if(end<addr)return false;
   for(long at=addr;at<end;){
    Region r;if(!Query(at,out r))return false;
    long next=r.Base.ToInt64()+(long)r.Size.ToUInt64();if(next<=at)return false;
    if(write?!Writable(r):(r.State!=Commit||!Readable(r.Protect)))return false;
    at=next;
   }
   return true;
  }
  // "region 0x... allocation 0x... size N MB" of an address (diagnostic text only).
  internal static string RegionOf(long at){
   Region r;if(!Query(at,out r))return "no region";
   return "region 0x"+r.Base.ToInt64().ToString("X")+" ("+((long)r.Size.ToUInt64()>>10)+" KB) allocation 0x"+r.Allocation.ToInt64().ToString("X");
  }
  [HandleProcessCorruptedStateExceptions,SecurityCritical]
  static bool CopyOut(long from,byte[] to,int n){try{Marshal.Copy(new IntPtr(from),to,0,n);return true;}catch(Exception){return false;}}
  [HandleProcessCorruptedStateExceptions,SecurityCritical]
  static bool CopyIn(byte[] from,long to){try{Marshal.Copy(from,0,new IntPtr(to),from.Length);return true;}catch(Exception){return false;}}
  // Compares memory with pattern[off, off+n) in place, without copying the memory into an array.
  [HandleProcessCorruptedStateExceptions,SecurityCritical]
  static bool SameIn(long addr,byte[] pattern,int off,int n){try{for(int i=0;i<n;i++)if(Marshal.ReadByte(new IntPtr(addr+i))!=pattern[off+i])return false;return true;}catch(Exception){return false;}}
  internal static bool Same(long addr,byte[] pattern,int off,int n){return Covered(addr,n,false)&&SameIn(addr,pattern,off,n);}
  internal static byte[] Read(long addr,int n){if(!Covered(addr,n,false))return null;var a=new byte[n];return CopyOut(addr,a,n)?a:null;}
  internal static void Store(long addr,byte[] b){if(b==null||b.Length==0||!Covered(addr,b.Length,true)||!CopyIn(b,addr)||!b.SequenceEqual(Read(addr,b.Length)??new byte[0]))throw new IOException("Forge data write failed");}

  // One search: head[ho, ho+hl) at p and tail[to, to+tl) at p+distance (p: any byte address).
  // Fast search (Ver03-010): any copy of the head at p holds the 7 head bytes from KeyOff on, and
  // exactly one of the addresses p+KeyOff .. p+KeyOff+3 is a multiple of 4. The 4-byte word there is
  // therefore one of the four Windows (head bytes KeyOff+j .. KeyOff+j+3, j = 0..3), and p is that
  // address minus KeyOff+j. The search reads memory as 4-byte words, finds the words equal to a window
  // and compares only those few candidates with the whole head and tail, in place.
  internal sealed class Pattern{
   internal readonly byte[] Head,Tail;internal readonly int HeadOff,HeadLen,Distance,TailOff,TailLen,KeyOff;
   internal readonly uint[] Windows=new uint[4];
   internal readonly List<long> Hits=new List<long>();
   internal Pattern(byte[] head,int ho,int hl,int distance,byte[] tail,int to,int tl){
    if(head==null||tail==null||hl<7||ho<0||ho+hl>head.Length||tl<1||to<0||to+tl>tail.Length)throw new ArgumentException("pattern");
    Head=head;HeadOff=ho;HeadLen=hl;Distance=distance;Tail=tail;TailOff=to;TailLen=tl;
    // The key offset with the most distinct bytes other than 0x00 and 0xFF among its 7 bytes, so that the
    // windows are rare in memory (zero pages and small numbers never pass the word filter).
    int best=0,score=-1;
    for(int k=0;k+7<=hl;k++){
     var seen=new HashSet<byte>();for(int i=0;i<7;i++){byte b=head[ho+k+i];if(b!=0&&b!=255)seen.Add(b);}
     int s=seen.Count*8;for(int j=0;j<4;j++){int low=head[ho+k+j]|head[ho+k+j+1]<<8;if(low==0||low==0xFFFF)s-=4;}
     if(s>score){score=s;best=k;}
    }
    KeyOff=best;for(int j=0;j<4;j++)Windows[j]=BitConverter.ToUInt32(head,ho+best+j);
   }
  }
  internal struct ScanStats{public long Bytes,Ms;public int Regions,Candidates;}
  internal static List<long> Find(byte[] head,int distance,byte[] tail){return FindPair(head,0,head.Length,distance,tail,0,tail.Length);}
  internal static List<long> FindPair(byte[] head,int ho,int hl,int distance,byte[] tail,int to,int tl){var p=new Pattern(head,ho,hl,distance,tail,to,tl);Scan(new[]{p});return p.Hits;}
  [HandleProcessCorruptedStateExceptions,SecurityCritical]
  static bool CopyWords(long from,int[] to,int count){try{Marshal.Copy(new IntPtr(from),to,0,count);return true;}catch(Exception){return false;}}
  // One pass over this process's private read-write memory for all patterns: every block of 1 MB is
  // copied once as 4-byte words; a word goes on only when its low 16 bits are those of a window
  // (a 64 KB table), and a candidate only when the word equals that window. Each candidate is then
  // compared with the head (in private read-write memory) and the tail in place. Only private read-write
  // data is searched; each block is checked again just before it is copied, because the game can release
  // memory meanwhile. The search buffer itself is skipped and cleared afterwards.
  internal static ScanStats Scan(Pattern[] patterns){
   var st=new ScanStats();var clock=Stopwatch.StartNew();
   int m=patterns.Length*4;var vals=new uint[m];var owner=new Pattern[m];var back=new int[m];var table=new bool[65536];
   for(int i=0;i<m;i++){var pt=patterns[i/4];vals[i]=pt.Windows[i%4];owner[i]=pt;back[i]=pt.KeyOff+i%4;table[vals[i]&0xFFFF]=true;}
   const int block=1024*1024;
   var words=new int[block/4];var h=GCHandle.Alloc(words,GCHandleType.Pinned);
   try{long scratch=h.AddrOfPinnedObject().ToInt64(),scratchEnd=scratch+block;const long limit=0x00007fffffff0000;
    long at=0;while(at<limit){Region r;if(!Query(at,out r))break;
     long begin=r.Base.ToInt64(),end=begin+(long)r.Size.ToUInt64();if(end<=at)break;at=end;
     if(!Writable(r)||(begin<scratchEnd&&scratch<end)||(begin&3)!=0)continue;
     st.Regions++;
     for(long p=begin;p<end;p+=block){int n=(int)Math.Min(block,end-p)&~3,count=n>>2;
      if(n==0||!Covered(p,n,true)||!CopyWords(p,words,count))continue;
      st.Bytes+=n;
      for(int i=Next(words,0,count,table);i<count;i=Next(words,i+1,count,table)){
       uint w=(uint)words[i];
       for(int v=0;v<m;v++){
        if(w!=vals[v])continue;
        var pt=owner[v];long c=p+4L*i-back[v];st.Candidates++;
        if(c<scratchEnd&&scratch<c+pt.HeadLen)continue;
        if(Covered(c,pt.HeadLen,true)&&SameIn(c,pt.Head,pt.HeadOff,pt.HeadLen)&&Same(c+pt.Distance,pt.Tail,pt.TailOff,pt.TailLen))pt.Hits.Add(c);
       }
      }
     }
    }
   }finally{Array.Clear(words,0,words.Length);h.Free();}
   st.Ms=clock.ElapsedMilliseconds;
   return st;
  }
  // The index of the next word from i on whose low 16 bits are marked in the table (count: none).
  // A separate method, so that the compiler keeps this loop's values in registers.
  [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
  static int Next(int[] words,int i,int count,bool[] table){
   for(;i<count;i++)if(table[words[i]&0xFFFF])return i;
   return count;
  }
 }
}

// Development-edition notes for the diagnostic panel (Diag.cs). The calls are compiled only with NR_DEV
// (the development edition); in the public edition they and their arguments are removed by the compiler.
static class Note{
 [Conditional("NR_DEV")]internal static void WorkerStarted(){
#if !NR_PUBLIC
  Diag.WorkerStarted();
#endif
 }
 [Conditional("NR_DEV")]internal static void Loaded(int weapons,int weaponRows,int relicRows){
#if !NR_PUBLIC
  Diag.Loaded(weapons,weaponRows,relicRows);
#endif
 }
 [Conditional("NR_DEV")]internal static void WorkerStopped(Exception e){
#if !NR_PUBLIC
  Diag.WorkerStopped(e);
#endif
 }
 [Conditional("NR_DEV")]internal static void TickFailed(Exception e){
#if !NR_PUBLIC
  Diag.TickFailed(e);
#endif
 }
 [Conditional("NR_DEV")]internal static void SearchBegin(bool withBanks){
#if !NR_PUBLIC
  Diag.SearchBegin(withBanks);
#endif
 }
 [Conditional("NR_DEV")]internal static void SearchEnd(Session.OwnData.ScanStats st,int normal,int flipped,int live,bool withBanks,int weaponBanks,int relicBanks){
#if !NR_PUBLIC
  Diag.SearchEnd(st.Ms,st.Bytes,st.Regions,normal,flipped,live,withBanks,weaponBanks,relicBanks);
#endif
 }
 [Conditional("NR_DEV")]internal static void BanksSearched(Session.OwnData.ScanStats st,int weaponBanks,int relicBanks){
#if !NR_PUBLIC
  Diag.BanksSearched(st.Ms,st.Bytes,weaponBanks,relicBanks);
#endif
 }
 [Conditional("NR_DEV")]internal static void Connected(long at,bool flipped,string how,string region){
#if !NR_PUBLIC
  Diag.Connected(at,flipped,how,region);
#endif
 }
 [Conditional("NR_DEV")]internal static void Lost(long at,string why){
#if !NR_PUBLIC
  Diag.Lost(at,why);
#endif
 }
 [Conditional("NR_DEV")]internal static void Stalled(int seconds){
#if !NR_PUBLIC
  Diag.Stalled(seconds);
#endif
 }
 [Conditional("NR_DEV")]internal static void ReadySet(){
#if !NR_PUBLIC
  Diag.ReadySet();
#endif
 }
 [Conditional("NR_DEV")]internal static void Request(long at,bool flipped,int kind){
#if !NR_PUBLIC
  Diag.Request(at,flipped,kind);
#endif
 }
 [Conditional("NR_DEV")]internal static void Step(string s){
#if !NR_PUBLIC
  Diag.Step(s);
#endif
 }
 [Conditional("NR_DEV")]internal static void Replied(bool ok,int status,int slot,long ms){
#if !NR_PUBLIC
  Diag.Replied(ok,status,slot,ms);
#endif
 }
 [Conditional("NR_DEV")]internal static void Event(string s){
#if !NR_PUBLIC
  Diag.Event(s);
#endif
 }
}
}
