# NIGHTREIGN Boss Arena Extended · v1.1.0 Beta 審査用ソース

[English](README.md) ・ [DLLのビルド](BUILD.md) ・ [配布物との対応](docs/REPRODUCIBILITY.md)

[Nexus Mods #980](https://www.nexusmods.com/eldenringnightreign/mods/980?tab=files) のメインファイルに対応します。オフラインで武器・遺物の効果を指定し、新たな個体を入手するためにゲーム内で2つのDLLを使います。ランチャーは専用セーブを指定します。**確認と再ビルドにはゲームもランチャーの実行も不要です。** この資料単体で遊ぶことはできません。

| 識別項目 | 審査対象 |
|---|---|
| 表示名 | NIGHTREIGN Boss Arena Extended V1.1.0 Beta |
| バージョン | 1.1.0、Ver03-010 公開版 |
| ファイル名 | `NIGHTREIGN_Boss_Arena_Extended_v1.1.0_Beta_RC_Ver03-010.zip` |
| 容量 | 63,470,383 バイト、74ファイル |
| SHA-256 | `2CF214802932DB572EE86738CE654711D5FF44ACE2B494098510A8A5EB2778E8` |

赤い×のリンク先は[このVirusTotal既存記録](https://www.virustotal.com/gui/file/2cf214802932db572ee86738ce654711d5ff44ace2b494098510a8a5eb2778e8)です。隔離画面には判定に使われた個別規則や対象ファイルの記載がありません。異なるハッシュの版は対象外です。

## 確認手順

1. [配布ZIP](evidence/RELEASE-SHA256.txt)と[格納ファイル全74件](evidence/PAYLOAD-SHA256.txt)を照合します。後者には配布時のハッシュ一覧自身も含みます。
2. [Host](src/Bridge.il)、[生成処理](src/Session.cs)、[アセンブリ情報](src/ForgeInfo.cs)、[ランチャーと設定](launcher/)の[原本6件](evidence/SOURCE-SHA256.txt)を確認します。
3. [依存関係](DEPENDENCIES.md)と[ビルド手順](BUILD.md)に従います。再ビルド2回とも全メソッドのILが一致しました。時刻とモジュール識別子の違いは[比較記録](evidence/rebuild-comparison.json)と[検証用スクリプト](verify.py)で確認できます。
4. [セキュリティ仕様と限界](docs/SECURITY.md)、[メモリアクセス](docs/MEMORY.md)、[外部通信の調査](docs/NETWORK.md)を確認します。記録されたUDPの送信元と問い合わせ内容は未確定です。

## 収録範囲

収録したのは自作DLLのソース、配布時の起動ファイルと設定、今回の審査用資料・検証ツールです。ゲーム由来の素材・スクリプト・データ表、第三者の実装、バイナリ、セーブ、個人のログは収録していません。再ビルドの対象はDLL 2点です。ゲームや第三者の著作物の再配布許諾、Nexus Modsの承認を示す資料ではありません。
