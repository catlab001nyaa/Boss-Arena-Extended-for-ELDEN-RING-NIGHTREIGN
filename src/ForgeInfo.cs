using System.Reflection;

[assembly: AssemblyTitle("NRForge - fixed item rows (NIGHTREIGN Boss Arena Extended)")]
#if NR_PUBLIC
[assembly: AssemblyDescription("Writes the chosen effects into the mod's own fixed weapon and relic rows inside nightreign.exe (in-process only) just before the player receives the item. Searches the game's private read-write memory for the mod's request block until it finds exactly one live block (method B1; repeated only while not connected), then checks only that block and writes its reply, slot and ready flags. Writes no files. No network access.")]
[assembly: AssemblyInformationalVersion("1.3.0 Ver03-010 public candidate (method B1)")]
#else
[assembly: AssemblyDescription("Writes the chosen effects into the mod's own fixed weapon and relic rows inside nightreign.exe (in-process only) just before the player receives the item. Searches the game's private read-write memory for the mod's request block until it finds exactly one live block (method B1; repeated only while not connected), then checks only that block and writes its reply, slot and ready flags. Writes no files. Optional map preview window for the MAP ID menu and a diagnostic panel (development edition). No network access.")]
[assembly: AssemblyInformationalVersion("1.3.0-dev Ver03-010 (method B1, diagnostic panel)")]
#endif
[assembly: AssemblyProduct("NIGHTREIGN Boss Arena Extended (offline mod)")]
[assembly: AssemblyVersion("1.3.0.0")]
[assembly: AssemblyFileVersion("1.3.0.0")]
