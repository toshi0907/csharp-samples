# csharp-samples

汎用的な機能を集めた C# のライブラリです。Visual Studio 2013 で開いてビルドできる構成にしています。

## 前提

| 項目 | 内容 |
| --- | --- |
| 開発環境 | Visual Studio 2013 以降 |
| 言語 | C# 5.0（`?.`、`$""`、`nameof` などの C# 6 以降の構文は使えません） |
| フレームワーク | .NET Framework 4.5 |
| テスト | 自前の簡易テストランナー（コンソール アプリ）。NuGet パッケージは使いません |

## 構成

| パス | 内容 |
| --- | --- |
| `CommonUtil.sln` | ソリューション（VS2013 形式） |
| `src/CommonUtil` | ライブラリ本体。`.cs` ファイルはすべてこのフォルダ直下に置く |
| `app` | `CommonUtil` を使ったアプリ。アプリごとに別のプロジェクトにする（追加のルールは [app/README.md](app/README.md) を参照） |
| `doc` | HTML のドキュメント。入口は [doc/index.html](doc/index.html)。ライブラリは `doc/src/<ファイル名>`、アプリは `doc/app/<アプリ名>` に、機能ごとにフォルダを分けて置く |
| `tests/CommonUtil.Tests` | 単体テストと簡易テストランナー（コンソール アプリ） |
| `scripts/Test-CompileItems.ps1` | `.cs` ファイルが csproj に登録されているかの確認 |
| `scripts/Test-Docs.ps1` | ファイル・アプリごとのドキュメントがあり、一覧と README からリンクされているか、リンク先があるか、バージョンと更新履歴が揃っているかの確認 |
| `scripts/Test-Standalone.ps1` | 各 `.cs` ファイルが他のファイルに依存せず、単独でコンパイルできるかの確認 |
| `scripts/Test-ClipOpen.ps1` | アプリ `ClipOpen` を実行した動作の確認（クリップボードの内容を上書きする） |
| `scripts/Test-ProjectLauncher.ps1` | アプリ `ProjectLauncher` を実行した動作の確認（マウスを操作する） |
| `.github/workflows/build.yml` | ビルドとテスト |

## 収録クラス

名前空間はすべて `CommonUtil` です（以前は `CSharpSamples` でした。各ファイルのバージョン 2.0.0 で変更しています）。表は `.cs` ファイルごとで、リンク先に各ファイルのドキュメント（メソッドの説明と使用例）があります。ドキュメントは HTML なので、リポジトリを取得して `doc/index.html` をブラウザーで開いてください（GitHub 上ではソースが表示されます）。各ファイルは他のファイルに依存しないので、必要なファイルだけをコピーして使えます（「ファイル単体で使える設計」を参照）。Windows フォームのコントロールも同じライブラリに含めています（`System.Windows.Forms` を参照）。

すべてのクラスは継承して使えます（「継承を前提にした設計」を参照）。`ExcelFile` と `OutlookClient` は、COM オブジェクトや COM の呼び出し、内部の処理（シートやフォルダの取得、メールの情報の作成など）を `protected` で公開しています。

Excel・Outlook を操作するクラスは COM の遅延バインディング（`Type.GetTypeFromProgID` とリフレクション）で実装しており、Office の相互運用アセンブリ（PIA）は参照しません。利用するコンピューターに Excel・Outlook がインストールされている必要があります。CI には Office が無いため、テストは Office を起動せずに確認できる部分（引数の検証、列名の変換、検索条件の組み立てなど）だけです。

| ファイル（主なクラス） | 内容 |
| --- | --- |
| [`Guard`](doc/src/Guard/index.html) | 引数チェック（null、空文字列、範囲） |
| [`StringUtility`](doc/src/StringUtility/index.html) | 先頭・末尾の切り出し、省略記号付きの切り詰め、行分割、全角・半角の変換、ファイル名に使えない文字の置換。変換する文字の種類（英数字・記号・空白・カタカナ）は同じファイルにある `CharacterWidthTargets` 列挙型で指定する |
| [`DateTimeUtility`](doc/src/DateTimeUtility/index.html) | 月初・月末、Unix 時間との変換、満年齢、現在時刻の文字列 |
| [`GlobalStopWatch`](doc/src/GlobalStopWatch/index.html) | ID（文字列）ごとのストップウォッチの管理（開始・停止・リセット・再開始、経過時間の取得、経過ミリ秒のコンソール出力）。未登録の ID は最初に使った時点で作成して計測を開始する。スレッドセーフ |
| [`RetryUtility`](doc/src/RetryUtility/index.html) | 失敗した処理（`Action`・`Func<T>`）の、回数と間隔を指定した再試行。再試行の対象にする例外を型または条件で指定できる |
| [`FileUtility`](doc/src/FileUtility/index.html) | フォルダ作成、共有モードでの読み込み（UTF-8 と Shift_JIS の自動切り替えも可）、一時ファイル経由の安全な保存、同じ名前のファイルを上書きしない移動 |
| [`CsvUtility`](doc/src/CsvUtility/index.html) | CSV の 1 行の分割と組み立て、テキスト全体の分割。行番号と項目は同じファイルにある `CsvLine` クラスで返す |
| [`IniFile`](doc/src/IniFile/index.html) | INI 形式の設定ファイルの読み書き。セクションとキーを指定した値（文字列・整数・小数・真偽値）の取得と設定、一覧の取得、削除ができる。キーが無い場合や変換できない場合は既定値を返す。文字コードを指定でき、保存時に元のファイルのコメント行・空行・並び順を維持する |
| [`JsonUtility`](doc/src/JsonUtility/index.html) | JSON とクラスの相互変換、型を決めない読み込みと `a.b[0]` のようなパスでの値の取り出し、インデントと改行付きの整形、UTF-8 のファイルの読み書き。不正な JSON のときに例外を投げずに false を返す `Try` 系のメソッドがある。標準の `JavaScriptSerializer` を使うため、`System.Web.Extensions` の参照が必要 |
| [`PathTypeUtility`](doc/src/PathTypeUtility/index.html) | 文字列が URL（http・https・ftp）・ファイル・フォルダのどれに当たるかの判定。ファイルとフォルダは存在するかどうかで判定し、結果は同じファイルにある `PathType` 列挙型（`None`・`Url`・`File`・`Directory`）で返す |
| [`PathSearch`](doc/src/PathSearch/index.html) | 指定したフォルダ（複数可）以下にあるフォルダとファイルの、名前（部分一致・ワイルドカード）での検索。複数のスレッドで読み取り、260 文字以上のパス、途中経過の取得、中止に対応する。見つかったものは同じファイルにある `PathEntry` クラスで返す。ほかに、名前を判定する `NameMatcher` クラスと、フォルダのパスが正しくないときの例外 `PathSearchFolderException` がある |
| [`ShortcutUtility`](doc/src/ShortcutUtility/index.html) | ショートカット（.lnk）とインターネット ショートカット（.url）のリンク先（パス・URL）の取得と、ショートカットかどうかの拡張子による判定 |
| [`FileIconUtility`](doc/src/FileIconUtility/index.html) | ファイル・フォルダ・拡張子に関連付けられた Windows のアイコンの取得。大きさは同じファイルにある `FileIconSize` 列挙型（`Small`・`Large`）で指定する |
| [`AssemblyUtility`](doc/src/AssemblyUtility/index.html) | アセンブリのビルド日付・ビルド日時（ファイルの最終書き込み日時）の文字列 |
| [`ProcessUtility`](doc/src/ProcessUtility/index.html) | フォルダをエクスプローラーで開く、ファイルを選択した状態でエクスプローラーを開く、ファイルをコピーしてから既定のアプリで開く、URL を開く、ワークスペース ファイルを VSCode で開く、コマンドを実行して標準出力・標準エラー・終了コードを取得する（タイムアウト・作業フォルダ・文字コードを指定可）。実行した結果は同じファイルにある `ProcessRunResult` クラスで返す |
| [`GitUtility`](doc/src/GitUtility/index.html) | インストール済みの `git.exe` を使った、リポジトリの情報（ルート・現在のブランチ・HEAD のコミット ID・リモート）、変更状態と差分、コミット ログ・ブランチ・タグの一覧の取得と、add・commit・checkout・fetch・pull・push。強制プッシュなどのデータを失う操作は含まない。fetch・pull・push はリモートと通信する。結果を表すクラス（`GitRepositoryInfo`・`GitRemoteInfo`・`GitStatusEntry`・`GitCommitInfo`・`GitBranchInfo`・`GitTagInfo`・`GitCommandResult`）、列挙型（`GitDiffTarget`・`GitChangeKind`）、例外 `GitException` は同じファイルにある |
| [`SingleInstance`](doc/src/SingleInstance/index.html) | 名前付きの `Mutex` を使ったアプリの二重起動の判定。破棄するか、プロセスが終了（異常終了を含む）すると、次のプロセスが起動できる。判定する範囲（ログオン中のセッション内・PC 全体）は同じファイルにある `SingleInstanceScope` 列挙型で指定する |
| [`ConsoleUtility`](doc/src/ConsoleUtility/index.html) | コンソールの標準出力をファイルへの出力に切り替える |
| [`Logger`](doc/src/Logger/index.html) | 日付別のログファイル（`<名前>_yyyyMMdd.log`）への出力。レベルによる絞り込み、例外の内容の出力、保存日数を過ぎたログファイルの削除ができる。スレッドセーフ。レベルは同じファイルにある `LogLevel` 列挙型（`Debug`・`Info`・`Warn`・`Error`）で指定し、書き込みの失敗は例外を投げずにイベント（`LogErrorEventArgs` クラス）で知らせる |
| [`ScreenUtility`](doc/src/ScreenUtility/index.html) | 画面（モニター）の情報の取得（モニターの数、すべてのモニター・プライマリ モニターの情報、仮想画面の範囲）と、マルチモニターでのウィンドウ配置の補助（点・範囲・フォームがあるモニターの判定、画面内に表示されるかの確認、作業領域に収める・中央に置く位置の計算）、2 つの矩形の重なりの判定。判定や計算はモニターの一覧を引数で渡しても使える。モニター 1 台分の情報（デバイス名、プライマリかどうか、範囲・作業領域、解像度、色数、表示設定の画素数、リフレッシュレート）は同じファイルにある `ScreenInfo` クラスで返す（作業領域の割合から位置・大きさを取得するメソッドもある） |
| [`ScreenCapture`](doc/src/ScreenCapture/index.html) | 画面の画像の取得（すべてのモニターを含む仮想画面全体、指定した範囲、ウィンドウ ハンドルで指定したウィンドウ）と、拡張子に合わせた形式（PNG・JPEG・BMP・GIF・TIFF）での保存。ウィンドウは他のウィンドウに隠れた部分も含めて取得する |
| [`ImageUtility`](doc/src/ImageUtility/index.html) | 画像ファイルをロックしない読み込みと、縦横比を保った縮小 |
| [`WindowHandleUtility`](doc/src/WindowHandleUtility/index.html) | ウィンドウ ハンドル（HWND）を使ったウィンドウの操作（表示中でタイトルのあるウィンドウの列挙、アクティブなウィンドウのハンドル・情報・位置と大きさの取得、指定したウィンドウの位置と大きさの取得、移動、Z オーダーとアクティブなウィンドウを変えない位置と大きさの変更、最小化・最大化の解除、アクティブ化、最前面表示の切り替え、最小化、ハンドルが有効かの判定、デバッグ用の一覧出力）。ウィンドウの情報（ハンドル、タイトル、プロセス ID・プロセス名）は同じファイルにある `WindowHandleItem` クラス、位置と大きさは `WindowRect` クラスで返す |
| [`ClipboardUtility`](doc/src/ClipboardUtility/index.html) | クリップボードのテキスト・画像・ファイルのドロップリストの取得・設定・有無の確認と、クリップボードのクリア。他のプロセスが使用している場合は再試行し（回数と間隔は変更可）、失敗したときに例外を投げるメソッドと、戻り値で知らせる `Try～` メソッドがある |
| [`KeyboardHook`](doc/src/KeyboardHook/index.html) | グローバル キーボード フック（アプリケーションがアクティブでないときも含めたキーの押下・離上の検出、キー入力を捨てる設定）。同じキーの複数回押しやキーの順次押し（Ctrl → Shift など）は、同じファイルにある `KeyboardHookSequence` クラスにキー・回数・間隔の上限を指定するだけで検出できる。ほかに、英字・数字の入力をためる `KeyboardHookTextInput`、独自の検出条件を作るための基底クラス `KeyboardHookItem`、キーの情報を表す `KeyboardHookEventArgs` がある |
| [`HotKey`](doc/src/HotKey/index.html) | グローバル ホットキー（Ctrl+Alt+V などの、修飾キーとキーの組み合わせ）の登録・解除と、押されたときのイベントでの通知。アプリケーションがアクティブでないときも通知し、押し続けたときの連続通知はしない。登録できないときに例外を投げる `Register` と、戻り値で知らせる `TryRegister` がある。修飾キーは同じファイルにある `HotKeyModifiers` 列挙型で指定し、押されたホットキーは `HotKeyEventArgs` クラスで受け取る |
| [`NoWheelNumericUpDown`](doc/src/NoWheelNumericUpDown/index.html) | マウスホイールで値が変わらない数値入力（Windows フォームのコントロール）。ホイールは親に渡すので、スクロール中に誤って値を変えない |
| [`NoWheelComboBox`](doc/src/NoWheelComboBox/index.html) | マウスホイールで選択項目が変わらないコンボボックス（Windows フォームのコントロール）。ホイールは親に渡すので、スクロール中に誤って選択を変えない |
| [`BufferedListView`](doc/src/BufferedListView/index.html) | 項目の追加や更新のたびにちらつかない一覧（Windows フォームの `ListView`） |
| [`ClipOpenPanel`](doc/src/ClipOpenPanel/index.html) | クリップボードを監視し、内容に合わせてファイル・フォルダ・URL を開くボタンと内容を表示するパネル（Windows フォームのコントロール）。ファイルは指定したフォルダへコピーして開く。継承すると、ボタンや判定の追加、内容の事前変換ができる。クリップボードの内容の判定は同じファイルにある `ClipOpenTarget` クラスで行う |
| [`SingleSelectCheckBoxGroup`](doc/src/SingleSelectCheckBoxGroup/index.html) | 登録した複数のチェックボックス（Windows フォーム）のうち 1 つだけをチェックできるようにする。チェックを外して 1 つも選ばない状態を許容するかはフラグで切り替え |
| [`ExcelFile`](doc/src/ExcelFile/index.html) | Excel のブックの操作（作成・開く、シートの追加・削除、セルや範囲の読み書き、最終行の取得、保存、PDF 出力）。列番号と列名の変換も提供。Excel が必要 |
| [`OutlookClient`](doc/src/OutlookClient/index.html) | Outlook の操作（件名でのメール検索〔部分一致・完全一致、フォルダ指定、サブフォルダを含む検索、最新のメールの検索・表示〕、受信日時と件名の一覧の取得、メールの送信・下書き保存、添付ファイルの保存）。取得したメールの情報（件名、差出人、受信日時、本文など）は同じファイルにある `OutlookMailInfo` クラスで返す。Outlook が必要 |

## 運用ルール

- **各ファイルは他のファイルに依存させません**。ファイル単体でコピーして使えるようにします（下の「ファイル単体で使える設計」を参照）。CI（`scripts/Test-Standalone.ps1`）で各ファイルを単独でコンパイルして確認します。
- 1 ファイルには 1 つの機能をまとめます。関連する型（結果を表す列挙型やクラスなど）は同じファイルにまとめてかまいません。ファイル名は主なクラスの名前と同じにします（例: `ScreenUtility.cs` に `ScreenUtility` と `ScreenInfo`）。
- ファイルは `src/CommonUtil` の直下に置きます（フォルダ分けはしない）。名前空間は `CommonUtil` に統一します。
- 旧形式の csproj なので、ファイルを追加したら `CommonUtil.csproj` の `<Compile Include>` にも追加します。Visual Studio から追加すれば自動で登録されます。登録漏れは CI で検出します。
- テストは `tests/CommonUtil.Tests` に `ファイル名Tests.cs` としてファイルと 1 対 1 で作ります。同じファイルにある型のテストも、同じテスト ファイルに書きます（書き方は下の「テスト」を参照）。
- NuGet パッケージは使いません。外部のライブラリが必要な場合も、まずは標準ライブラリで実現できないか検討します。
- 公開するメンバーには XML ドキュメントコメントを書きます（無いとビルドが警告になり、CI ではエラーになります）。コメントは簡潔にし、詳しい説明はドキュメント（下の「ドキュメント」を参照）に書きます。
- ファイルごとにドキュメント（`doc/src/ファイル名/index.html`）を作り、`doc/src/index.html` と README の「収録クラス」の表からリンクします（下の「ドキュメント」を参照）。
- 文字コードは BOM 付き UTF-8、改行コードは CRLF です。
- クラスは**継承して使うことを前提**に作ります（下の「継承を前提にした設計」を参照）。
- 既存のメソッドなどの**仕様を変える場合は、利用者が気付けるように、そのままではビルドできない形で変えます**（例: メソッド名を変える）。同じ名前のまま動作だけを変えることはしません（下の「仕様変更の書き換え方」を参照）。
- 各 `.cs` ファイルは**ファイルごとにバージョンを付けて管理**し、変更点をドキュメントの末尾の「更新履歴」に書きます（下の「バージョン管理と更新履歴」を参照）。

## ドキュメント

クラスとアプリの詳しい説明はソースコードのコメントではなく、`doc` フォルダの HTML に書きます。機能（`.cs` ファイル・アプリ）ごとにフォルダを分けます。

```
doc/
  index.html              入口
  style.css               すべてのページで使うスタイル
  src/
    index.html            ライブラリの一覧
    <ファイル名>/index.html
  app/
    index.html            アプリの一覧
    <アプリ名>/index.html
```

| 項目 | ルール |
| --- | --- |
| ファイル | `.cs` ファイルごとに `doc/src/<ファイル名>/index.html` を作る（例: `StringUtility.cs` → `doc/src/StringUtility/index.html`）。1 つの `.cs` ファイルに複数の型がある場合は、同じページに型ごとの見出し（`<h2>`）を作って説明する。アプリは `doc/app/<アプリ名>/index.html` を作る |
| HTML の書き方 | 既存のページをコピーして作る（生成ツールは使わず、HTML を直接編集する）。CI が XML として読み込むので、`<meta ... />` のようにタグを必ず閉じ、`<`・`>`・`&` は `&lt;`・`&gt;`・`&amp;` と書く（`&nbsp;` などのほかの名前付きの文字参照は使わない）。`<h2>` と `<h3>` には `id` を付け、ページの先頭の目次からリンクする。スクリプトや外部のファイル（CDN など）は使わない |
| 内容 | クラスの説明（何をするクラスか、前提や注意点）、メソッド・プロパティの説明（引数・戻り値の扱い、null や範囲外の場合の動作、投げる例外）、使用例。派生クラスで使える `protected` のメンバーと、継承して使う例も書く |
| 一覧 | `doc/src/index.html`（アプリは `doc/app/index.html`）の表と、README の「収録クラス」の表の行（`.cs` ファイルごと）から、ドキュメントにリンクする。同じファイルにある型も README の内容の欄に書く |
| ソースコードのコメント | XML ドキュメントコメントは簡潔にする。`<summary>` は何をするかを 1 文で書き、`<param>`・`<returns>` も 1 文にする。`<remarks>`・`<example>`・`<exception>` は書かず、ドキュメントに書く。メソッドの中のコメントは、処理の理由を 1 行で書く |
| 更新 | クラスやメソッドを追加・変更したら、ドキュメントと README も更新する。`.cs` ファイルを変更したらバージョンを上げ、ドキュメントの末尾の「更新履歴」に変更点を書く（下の「バージョン管理と更新履歴」を参照）。ドキュメントが無い場合や一覧・README のリンクが無い場合、リンク先が無い場合、バージョンと更新履歴が揃っていない場合は CI（`scripts/Test-Docs.ps1`）がエラーにする |

## 仕様変更の書き換え方

各ファイルは単体でコピーして使われるため、利用者は新しいファイルに差し替えたときに初めて変更を知ることになります。同じ名前・同じ引数のまま動作が変わると、ビルドは通ったまま実行結果だけが変わり、利用者は気付けません。そこで、既存のメンバーの仕様を変える場合は、**差し替えたときにビルドエラーになる形**で変えます。

| 対象 | ルール |
| --- | --- |
| 仕様変更に当たるもの | 公開・`protected` のメンバー（メソッド、プロパティ、コンストラクター、イベント、列挙型の値）について、戻り値、引数の意味、null や範囲外の扱い、投げる例外の種類、既定値、副作用（ファイルの作成・上書きなど）が変わる変更 |
| 書き換え方 | 同じ名前・同じ引数のまま動作を変えない。新しい仕様のメンバーを別の名前（または別の引数）で作り、古いメンバーは削除する。名前は新しい仕様が分かるものにする（例: `Left` が null を渡されたときに null ではなく空文字列を返すように変えるなら `LeftOrEmpty` にする） |
| 古いメンバーを残す場合 | 移行先を伝えたい場合は、古いメンバーに `[Obsolete("〜は仕様が変わりました。新しい仕様の 〜 を使ってください。", true)]` を付けて残してもよい（第 2 引数を `true` にして、使うとビルドエラーになるようにする）。中身は `throw new NotSupportedException(...)` にする |
| ビルドエラーにできない場合 | 不具合の修正など、名前を変えずに動作を直す場合は、ドキュメントの「更新履歴」に変更前と変更後の動作を具体的に書く |
| バージョン | 仕様変更はメジャー バージョンを上げる（下の「バージョン管理と更新履歴」を参照） |
| テストとドキュメント | 古いメンバーのテストは新しいメンバーのテストに書き換え、ドキュメントの説明と使用例も新しいメンバーに合わせる |

例: `StringUtility.Left` を、null を渡されたときに空文字列を返す仕様に変える場合（同じ名前のまま動作を変えず、新しい名前で作る）

```csharp
// 古いメソッドは、移行先を伝えるために残す（使うとビルドエラーになる）
[Obsolete("Left は仕様が変わりました。null の場合に空文字列を返す LeftOrEmpty を使ってください。", true)]
public static string Left(string value, int length)
{
    throw new NotSupportedException("LeftOrEmpty を使ってください。");
}

/// <summary>
/// 文字列の先頭から指定した長さを取り出し、null の場合は空文字列を返します。
/// </summary>
/// <param name="value">対象の文字列。</param>
/// <param name="length">取り出す文字数。</param>
/// <returns>先頭の文字列。</returns>
public static string LeftOrEmpty(string value, int length)
{
    // 新しい仕様の処理
}
```

## バージョン管理と更新履歴

`src/CommonUtil` の `.cs` ファイルは、ライブラリ全体ではなく**ファイルごとにバージョンを付けて管理**します。コピーして使ったファイルがどのバージョンかを、ファイルだけで確認できるようにするためです。

| 項目 | ルール |
| --- | --- |
| バージョンの形式 | `メジャー.マイナー.パッチ`（例: `1.2.0`）。最初のバージョンは `1.0.0` |
| 上げ方 | 仕様変更（上の「仕様変更の書き換え方」に当たる変更や、メンバーの削除・名前の変更）はメジャーを上げ、マイナーとパッチを 0 にする。後方互換のある機能の追加（メンバーや型の追加）はマイナーを上げ、パッチを 0 にする。後方互換のある不具合の修正や内部の処理の変更はパッチを上げる。1 つのプルリクエストで上げるのは 1 回だけにする |
| ドキュメントだけの変更 | `.cs` ファイルを変更しない場合（説明の追記や誤字の修正）はバージョンを上げない |
| `.cs` ファイル | 1 行目（BOM の直後）に `// バージョン: 1.0.0（変更点は doc/src/ファイル名/index.html の「更新履歴」を参照）` の形でバージョンを書く |
| ドキュメント | 「ソース:」の行の後に `<p class="version">バージョン: 1.0.0（変更点は末尾の「<a href="#history">更新履歴</a>」を参照）</p>` の形でバージョンを書き、ページの末尾に `<h2 id="history">更新履歴</h2>` の見出しと表（バージョン・日付・変更点）を置く。新しいバージョンを上に書く |
| 変更点の書き方 | 利用者が差し替えるときに必要な情報を書く。追加・変更・削除したメンバーの名前、仕様変更の場合は変更前と変更後の動作と移行先のメンバーを書く。日付は `yyyy-MM-dd` |
| 確認 | `.cs` ファイルのバージョン、ドキュメントのバージョン、更新履歴の表の先頭行のバージョンが同じかを CI（`scripts/Test-Docs.ps1`）で確認する |

例: `doc/src/StringUtility/index.html` の末尾

```html
<h2 id="history">更新履歴</h2>

<p>新しいバージョンを上に書きます。バージョンの付け方は <a href="../../../README.md">README</a> の「バージョン管理と更新履歴」を参照してください。</p>

<div class="table"><table>
<thead>
<tr><th>バージョン</th><th>日付</th><th>変更点</th></tr>
</thead>
<tbody>
<tr><td>2.0.0</td><td>2027-01-10</td><td>仕様変更: <code>Left</code> を <code>LeftOrEmpty</code> に変更（<code>Left</code> は使うとビルドエラーになる）。<code>Left</code> は <code>value</code> が null の場合に null を返していたが、<code>LeftOrEmpty</code> は空文字列を返す。</td></tr>
<tr><td>1.1.0</td><td>2026-12-20</td><td><code>Mid(string value, int start, int length)</code> を追加。</td></tr>
<tr><td>1.0.0</td><td>2026-12-17</td><td>更新履歴の記録を開始（この時点の内容を 1.0.0 とする）。</td></tr>
</tbody>
</table></div>
```

## ファイル単体で使える設計

ライブラリの `.cs` ファイルは、それぞれ単独でコピーして別のプロジェクトに追加しても使えるようにします。

| 対象 | ルール |
| --- | --- |
| 他のファイルへの依存 | ライブラリ内の他のファイルにある型やメソッドを使わない（`Guard` や `FileUtility` も使わない）。使ってよいのは .NET Framework 4.5 の標準ライブラリ（`System`・`System.Core`・`System.Drawing`・`System.Web.Extensions`・`System.Windows.Forms`）だけ。`System.Web.Extensions` を使うのは `JsonUtility` だけ |
| 関連する型 | 一緒に使う型（結果を表す列挙型、情報を表すクラスなど）は同じファイルにまとめる（例: `PathTypeUtility.cs` の `PathType`） |
| 共通の処理 | 引数チェックのように複数のファイルで必要な処理は、他のファイルを呼ばずに各ファイルに書く。引数チェックの補助メソッドは `private static` の `ThrowIfNull`・`ThrowIfNullOrEmpty`・`ThrowIfOutOfRange` とし、例外の種類とメッセージを `Guard` と揃える |
| 確認 | CI（`scripts/Test-Standalone.ps1`）で各ファイルを 1 つずつ単独でコンパイルし、依存があればエラーにする |

テスト（`tests/CommonUtil.Tests`）は、テスト ランナーと `Assert` を使うため、この対象外です。

## 継承を前提にした設計

ライブラリのクラスは、利用者がそのまま使うだけでなく、派生クラスを作って機能を追加したり動作を変えたりできるようにします。

| 対象 | ルール |
| --- | --- |
| クラス | `sealed` にしない。`static class` にもしない（静的クラスは継承できないため） |
| 静的メソッドだけのクラス | `public class` にし、引数なしの `protected` コンストラクターを置く（インスタンスは作らせず、継承だけできるようにする）。メソッドは `public static` のままにし、呼び出し方（`StringUtility.Left(...)` など）は変えない。派生クラスでは基底クラスのメソッドをクラス名なしで呼べ、メソッドを追加できる |
| 公開するインスタンス メンバー | メソッドとプロパティは `virtual` にし、派生クラスで `override` できるようにする |
| 内部の処理 | 派生クラスで使いたい・差し替えたい処理は `private` ではなく `protected`（インスタンス メソッドなら `protected virtual`）にする。補助的な静的メソッド（COM の呼び出しなど）は `protected static` にする。ただし、各ファイルに置く引数チェックの補助メソッドは `private static` にする |
| フィールド | `private` のままにし、派生クラスに必要なものは `protected` のプロパティで公開する |
| 定数 | 派生クラスで使うものは `protected const` にする |
| コンストラクター | `virtual` メンバーをコンストラクターから呼ばない（派生クラスの初期化前に呼ばれるため） |
| ファクトリ メソッド | `Create()` や `Open()` のように静的メソッドでインスタンスを作るクラスは、`protected` コンストラクターと、派生クラスのインスタンスを作れる `protected static` のジェネリック版（例: `Open<T>(path, readOnly, factory)`）を用意する |
| `IDisposable` | Dispose パターンにする。`public void Dispose()` は `Dispose(true)` と `GC.SuppressFinalize(this)` を呼ぶだけにし、解放処理は `protected virtual void Dispose(bool disposing)` に書く。派生クラスは `override` して最後に `base.Dispose(disposing)` を呼ぶ。破棄済みかどうかは `protected` の `IsDisposed` と `ThrowIfDisposed()` で確認できるようにする |
| テスト | 継承できることを確認するテストを書く（テスト内に派生クラスを作り、`protected` のメンバーや `override` が使えることを確認する） |

静的メソッドは `override` できません。インスタンスの処理の中で使う部分を派生クラスで差し替えられるようにしたい場合は、その部分を `protected virtual` のインスタンス メソッドに分けます。

例: `StringUtility` を継承してメソッドを追加する

```csharp
public class MyStringUtility : StringUtility
{
    protected MyStringUtility()
    {
    }

    public static string LeftOrEmpty(string value, int length)
    {
        return DefaultIfEmpty(Left(value, length), string.Empty);
    }
}
```

例: `ExcelFile` を継承して、派生クラスのインスタンスを開く

```csharp
public class MyExcelFile : ExcelFile
{
    protected MyExcelFile(object application, object workbook)
        : base(application, workbook)
    {
    }

    public static new MyExcelFile Open(string path, bool readOnly)
    {
        return Open(path, readOnly, (app, book) => new MyExcelFile(app, book));
    }

    public override void Save()
    {
        // 保存前の処理を追加する
        base.Save();
    }
}
```

## ローカルでのビルド（Windows）

Visual Studio 2013 以降で `CommonUtil.sln` を開いてビルドします。NuGet パッケージの復元は不要です。

テストは、`CommonUtil.Tests` をスタートアップ プロジェクトにして「デバッグなしで開始」（Ctrl+F5）で実行します。結果はコンソールに `PASS` / `FAIL` で表示され、失敗があると終了コードが 1 になります。ビルド後に `tests\CommonUtil.Tests\bin\Debug\CommonUtil.Tests.exe` を直接実行してもかまいません。引数に名前の一部（例: `GuardTests`、`StringUtilityTests.Left`）を渡すと、名前にその文字列を含むテストだけを実行します。

## テスト

NUnit に似た書き方の簡易テストランナーを `tests/CommonUtil.Tests` に用意しています。テスト クラスは public にし、引数なしのコンストラクターを持たせます。

| 書き方 | 内容 |
| --- | --- |
| `[Test]` | 引数なしのテスト メソッド（public） |
| `[TestCase(引数...)]` | 引数付きのテスト メソッド。付けた数だけ実行する |
| `[SetUp]` / `[TearDown]` | 各テストの前と後（失敗時も）に呼ぶメソッド |
| `Assert.AreEqual` / `AreNotEqual` / `IsTrue` / `IsFalse` / `IsEmpty` | 値の確認 |
| `Assert.SequenceEqual` | コレクションの要素を順に比較 |
| `Assert.Throws<T>` / `DoesNotThrow` | 例外の確認（`Throws<T>` は型が完全に一致する場合だけ成功） |
| `Assert.IsInheritable` | クラスが継承を前提にした作りか（sealed・static class でなく、公開するインスタンス メンバーが virtual か）の確認 |

テストはすべて STA スレッドで実行するので、Windows フォームのコントロールもそのまま扱えます。Visual Studio のテスト エクスプローラーには表示されません。

`GitUtilityTests` の実行には Git for Windows のインストールが必要です（一時フォルダに作ったダミーのリポジトリだけを使い、ネットワークと利用者の git の設定は使いません）。

## GitHub Actions

プルリクエストと `main` への push で、ビルド（C# 5.0、警告はエラー扱い。`app` のアプリも含む）とテスト、`CsvToMarkdown`・`CsvToPlantUml`・`ClipOpen`・`PathFinder`・`ProjectLauncher` の動作確認を実行します。ランナーに .NET Framework 4.5 の Targeting Pack が無いため、CI でだけ NuGet から参照アセンブリを取得しています。実行結果の Artifacts から、ビルドしたライブラリ（`CommonUtil`）、アプリ（`Apps`）、テスト結果（`TestResults`）をダウンロードできます。
