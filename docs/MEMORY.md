# Memory access in the shipped worker

[Source](../src/Session.cs) · [Security boundaries](SECURITY.md)

## Purpose and scope

The player chooses effects before receiving a new weapon or relic. A game-side menu signals its selection through the mod's event flags. The helper prepares a preallocated item row and reports the selected slot to the menu. The intended result is a new item. This process does not edit a save file directly. The game performs acquisition and persistence. Persistence across sessions was not tested in this review.

[Session.Start](../src/Session.cs#L112-L128) checks the current process name. In the reviewed worker the sole platform import is [VirtualQuery](https://learn.microsoft.com/en-us/windows/win32/api/memoryapi/nf-memoryapi-virtualquery). [Managed interop](https://learn.microsoft.com/en-us/dotnet/api/system.runtime.interopservices.marshal.copy?view=netframework-4.8.1) copies bytes within the hosting process. No remote-process read/write APIs, remote thread creation or changes to page protection were found. The separate ME3 loader is not covered by that statement.

## What is read

- **Discovery reads broadly.** [The search](../src/Session.cs#L556-L579) walks regions in the current process and reads eligible committed, private, read/write pages in chunks of up to 1 MiB. It excludes the scanner's scratch region. Discovery can read unrelated game data transiently. There is no claim that only the final target bytes are examined. Targeted reads use a [more general readable-page check](../src/Session.cs#L486-L519).
- **Timing.** The initial search is scheduled 15 seconds after loading configuration. Unsuccessful searches are rescheduled after 10, 15, 20 and then 30 seconds. Cached item banks can be rescanned separately when invalid. There is no fixed session-wide search count.
- **Connection.** The [request area](../src/Session.cs#L235-L249) is 40 bytes. Two eight-byte markers surround 24 bytes. The discovery path limits the number of candidates it will probe to 256 and requires one live result. The [probe](../src/Session.cs#L356-L400) looks for two heartbeat transitions in a window of up to three seconds. The connected worker polls at roughly 200 ms, pauses processing after ten seconds of silence and drops the connection after 25 seconds. The [previous-location path](../src/Session.cs#L328-L354) can watch the former block once per second and recheck its liveness without establishing global uniqueness again.

## What can change

| Intended destination | Bytes in that object, zero-based | Scope |
|---|---|---|
| Request block | 27, 28, 29 | Reply, slot and ready state. A weapon can receive an intermediate acceptance code. |
| Weapon row, 48 bytes | [12,24) and [28,36) | 20 bytes per validated copy of the selected row, out of 398 weapon rows in the release data |
| Relic row, 48 bytes | [16,28) and [32,44) | 24 bytes per validated copy of the selected row, out of 24 relic rows |

The ranges exclude the right endpoint. They are per object. Multiple copies and separate control-byte writes mean these counts are not totals for an entire request. The [field definitions](../src/Session.cs#L68-L84), [allowed values](../src/Session.cs#L165-L225), [request checks](../src/Session.cs#L287-L325), [bank validation](../src/Session.cs#L404-L434) and [store checks](../src/Session.cs#L486-L519) should be reviewed together.

The worker compares two normalized request reads about 50 ms apart, checks fixed fields and allowed values, validates bank boundaries and static row content, and writes to known valid copies. Each write checks committed private read/write coverage and reads back the affected bytes. Reply logic compares the selection and request state again. Success represents the worker's response. It does not establish receipt or purchase by the game.

## Limits of these checks

Validation and writing are separate operations. Pages can change between them. A new copy may appear, multiple stores may complete only in part, and a later request can have identical content. The released worker has no atomic transaction across copies or general rollback. A ready bit is not proof that every bank has been found. If a success reply might have been consumed, blind retry or rollback could change game state. Future changes should preserve item identities, revalidate before each store and stop generation on ambiguity. None of these proposals have been applied to the snapshot.

## 日本語要旨

探索では同一プロセスの広い領域を読みます。書き込み対象は応答用3バイトと、選択した固定行の一部で、写しごとに武器20バイトまたは遺物24バイトです。書き戻しの照合はありますが、複数の写しの一括更新や異常時の全面復元は保証されません。入手や保存の完了はゲーム側の処理です。
