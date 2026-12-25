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
| `src/CommonUtil` | ライブラリ本体。`.cs` ファイルはすべてこのフォルダ直下に置く。ファイルごとのドキュメント（`ファイル名.md`）も同じフォルダに置く |
| `app` | `CommonUtil` を使ったアプリ。アプリごとに別のプロジェクトにする（一覧と追加のルールは [app/README.md](app/README.md) を参照） |
| `tests/CommonUtil.Tests` | 単体テストと簡易テストランナー（コンソール アプリ） |
| `scripts/Test-CompileItems.ps1` | `.cs` ファイルが csproj に登録されているかの確認 |
| `scripts/Test-Docs.ps1` | ファイルごとのドキュメントがあり、README からリンクされているかと、バージョンと更新履歴が揃っているかの確認 |
| `scripts/Test-Standalone.ps1` | 各 `.cs` ファイルが他のファイルに依存せず、単独でコンパイルできるかの確認 |
| `scripts/Test-ClipOpen.ps1` | アプリ `ClipOpen` を実行した動作の確認（クリップボードの内容を上書きする） |
| `.github/workflows/build.yml` | ビルドとテスト |

## 収録クラス

名前空間はすべて `CommonUtil` です（以前は `CSharpSamples` でした。各ファイルのバージョン 2.0.0 で変更しています）。表は `.cs` ファイルごとで、リンク先に各ファイルのドキュメント（メソッドの説明と使用例）があります。各ファイルは他のファイルに依存しないので、必要なファイルだけをコピーして使えます（「ファイル単体で使える設計」を参照）。Windows フォームのコントロールも同じライブラリに含めています（`System.Windows.Forms` を参照）。

すべてのクラスは継承して使えます（「継承を前提にした設計」を参照）。`ExcelFile` と `OutlookClient` は、COM オブジェクトや COM の呼び出し、内部の処理（シートやフォルダの取得、メールの情報の作成など）を `protected` で公開しています。

Excel・Outlook を操作するクラスは COM の遅延バインディング（`Type.GetTypeFromProgID` とリフレクション）で実装しており、Office の相互運用アセンブリ（PIA）は参照しません。利用するコンピューターに Excel・Outlook がインストールされている必要があります。CI には Office が無いため、テストは Office を起動せずに確認できる部分（引数の検証、列名の変換、検索条件の組み立てなど）だけです。

| ファイル（主なクラス） | 内容 |
| --- | --- |
| [`Guard`](src/CommonUtil/Guard.md) | 引数チェック（null、空文字列、範囲） |
| [`StringUtility`](src/CommonUtil/StringUtility.md) | 先頭・末尾の切り出し、省略記号付きの切り詰め、行分割、全角・半角の変換、ファイル名に使えない文字の置換。変換する文字の種類（英数字・記号・空白・カタカナ）は同じファイルにある `CharacterWidthTargets` 列挙型で指定する |
| [`DateTimeUtility`](src/CommonUtil/DateTimeUtility.md) | 月初・月末、Unix 時間との変換、満年齢、現在時刻の文字列 |
| [`GlobalStopWatch`](src/CommonUtil/GlobalStopWatch.md) | ID（文字列）ごとのストップウォッチの管理（開始・停止・リセット・再開始、経過時間の取得、経過ミリ秒のコンソール出力）。未登録の ID は最初に使った時点で作成して計測を開始する。スレッドセーフ |
| [`RetryUtility`](src/CommonUtil/RetryUtility.md) | 失敗した処理（`Action`・`Func<T>`）の、回数と間隔を指定した再試行。再試行の対象にする例外を型または条件で指定できる |
| [`FileUtility`](src/CommonUtil/FileUtility.md) | フォルダ作成、共有モードでの読み込み、一時ファイル経由の安全な保存 |
| [`CsvUtility`](src/CommonUtil/CsvUtility.md) | CSV の 1 行の分割と組み立て |
| [`IniFile`](src/CommonUtil/IniFile.md) | INI 形式の設定ファイルの読み書き。セクションとキーを指定した値（文字列・整数・小数・真偽値）の取得と設定、一覧の取得、削除ができる。キーが無い場合や変換できない場合は既定値を返す。文字コードを指定でき、保存時に元のファイルのコメント行・空行・並び順を維持する |
| [`PathTypeUtility`](src/CommonUtil/PathTypeUtility.md) | 文字列が URL（http・https・ftp）・ファイル・フォルダのどれに当たるかの判定。ファイルとフォルダは存在するかどうかで判定し、結果は同じファイルにある `PathType` 列挙型（`None`・`Url`・`File`・`Directory`）で返す |
| [`AssemblyUtility`](src/CommonUtil/AssemblyUtility.md) | アセンブリのビルド日付・ビルド日時（ファイルの最終書き込み日時）の文字列 |
| [`ProcessUtility`](src/CommonUtil/ProcessUtility.md) | フォルダをエクスプローラーで開く、ファイルをコピーしてから既定のアプリで開く、URL を開く、ワークスペース ファイルを VSCode で開く、コマンドを実行して標準出力・標準エラー・終了コードを取得する（タイムアウト・作業フォルダ・文字コードを指定可）。実行した結果は同じファイルにある `ProcessRunResult` クラスで返す |
| [`SingleInstance`](src/CommonUtil/SingleInstance.md) | 名前付きの `Mutex` を使ったアプリの二重起動の判定。破棄するか、プロセスが終了（異常終了を含む）すると、次のプロセスが起動できる。判定する範囲（ログオン中のセッション内・PC 全体）は同じファイルにある `SingleInstanceScope` 列挙型で指定する |
| [`ConsoleUtility`](src/CommonUtil/ConsoleUtility.md) | コンソールの標準出力をファイルへの出力に切り替える |
| [`Logger`](src/CommonUtil/Logger.md) | 日付別のログファイル（`<名前>_yyyyMMdd.log`）への出力。レベルによる絞り込み、例外の内容の出力、保存日数を過ぎたログファイルの削除ができる。スレッドセーフ。レベルは同じファイルにある `LogLevel` 列挙型（`Debug`・`Info`・`Warn`・`Error`）で指定し、書き込みの失敗は例外を投げずにイベント（`LogErrorEventArgs` クラス）で知らせる |
| [`ScreenUtility`](src/CommonUtil/ScreenUtility.md) | 画面（モニター）の情報の取得（モニターの数、すべてのモニター・プライマリ モニターの情報、仮想画面の範囲）と、マルチモニターでのウィンドウ配置の補助（点・範囲・フォームがあるモニターの判定、画面内に表示されるかの確認、作業領域に収める・中央に置く位置の計算）、2 つの矩形の重なりの判定。判定や計算はモニターの一覧を引数で渡しても使える。モニター 1 台分の情報（デバイス名、プライマリかどうか、範囲・作業領域、解像度、色数、表示設定の画素数、リフレッシュレート）は同じファイルにある `ScreenInfo` クラスで返す（作業領域の割合から位置・大きさを取得するメソッドもある） |
| [`ScreenCapture`](src/CommonUtil/ScreenCapture.md) | 画面の画像の取得（すべてのモニターを含む仮想画面全体、指定した範囲、ウィンドウ ハンドルで指定したウィンドウ）と、拡張子に合わせた形式（PNG・JPEG・BMP・GIF・TIFF）での保存。ウィンドウは他のウィンドウに隠れた部分も含めて取得する |
| [`WindowHandleUtility`](src/CommonUtil/WindowHandleUtility.md) | ウィンドウ ハンドル（HWND）を使ったウィンドウの操作（表示中でタイトルのあるウィンドウの列挙、アクティブなウィンドウのハンドル・情報・位置と大きさの取得、指定したウィンドウの位置と大きさの取得、移動、アクティブ化、最前面表示の切り替え、最小化、ハンドルが有効かの判定、デバッグ用の一覧出力）。ウィンドウの情報（ハンドル、タイトル、プロセス ID・プロセス名）は同じファイルにある `WindowHandleItem` クラス、位置と大きさは `WindowRect` クラスで返す |
| [`ClipboardUtility`](src/CommonUtil/ClipboardUtility.md) | クリップボードのテキスト・画像・ファイルのドロップリストの取得・設定・有無の確認と、クリップボードのクリア。他のプロセスが使用している場合は再試行し（回数と間隔は変更可）、失敗したときに例外を投げるメソッドと、戻り値で知らせる `Try～` メソッドがある |
| [`KeyboardHook`](src/CommonUtil/KeyboardHook.md) | グローバル キーボード フック（アプリケーションがアクティブでないときも含めたキーの押下・離上の検出、キー入力を捨てる設定）。同じキーの複数回押しやキーの順次押し（Ctrl → Shift など）は、同じファイルにある `KeyboardHookSequence` クラスにキー・回数・間隔の上限を指定するだけで検出できる。ほかに、英字・数字の入力をためる `KeyboardHookTextInput`、独自の検出条件を作るための基底クラス `KeyboardHookItem`、キーの情報を表す `KeyboardHookEventArgs` がある |
| [`HotKey`](src/CommonUtil/HotKey.md) | グローバル ホットキー（Ctrl+Alt+V などの、修飾キーとキーの組み合わせ）の登録・解除と、押されたときのイベントでの通知。アプリケーションがアクティブでないときも通知し、押し続けたときの連続通知はしない。登録できないときに例外を投げる `Register` と、戻り値で知らせる `TryRegister` がある。修飾キーは同じファイルにある `HotKeyModifiers` 列挙型で指定し、押されたホットキーは `HotKeyEventArgs` クラスで受け取る |
| [`NoWheelNumericUpDown`](src/CommonUtil/NoWheelNumericUpDown.md) | マウスホイールで値が変わらない数値入力（Windows フォームのコントロール）。ホイールは親に渡すので、スクロール中に誤って値を変えない |
| [`NoWheelComboBox`](src/CommonUtil/NoWheelComboBox.md) | マウスホイールで選択項目が変わらないコンボボックス（Windows フォームのコントロール）。ホイールは親に渡すので、スクロール中に誤って選択を変えない |
| [`SingleSelectCheckBoxGroup`](src/CommonUtil/SingleSelectCheckBoxGroup.md) | 登録した複数のチェックボックス（Windows フォーム）のうち 1 つだけをチェックできるようにする。チェックを外して 1 つも選ばない状態を許容するかはフラグで切り替え |
| [`ExcelFile`](src/CommonUtil/ExcelFile.md) | Excel のブックの操作（作成・開く、シートの追加・削除、セルや範囲の読み書き、最終行の取得、保存、PDF 出力）。列番号と列名の変換も提供。Excel が必要 |
| [`OutlookClient`](src/CommonUtil/OutlookClient.md) | Outlook の操作（件名でのメール検索〔部分一致・完全一致、フォルダ指定、サブフォルダを含む検索、最新のメールの検索・表示〕、受信日時と件名の一覧の取得、メールの送信・下書き保存、添付ファイルの保存）。取得したメールの情報（件名、差出人、受信日時、本文など）は同じファイルにある `OutlookMailInfo` クラスで返す。Outlook が必要 |

## 運用ルール

- **各ファイルは他のファイルに依存させません**。ファイル単体でコピーして使えるようにします（下の「ファイル単体で使える設計」を参照）。CI（`scripts/Test-Standalone.ps1`）で各ファイルを単独でコンパイルして確認します。
- 1 ファイルには 1 つの機能をまとめます。関連する型（結果を表す列挙型やクラスなど）は同じファイルにまとめてかまいません。ファイル名は主なクラスの名前と同じにします（例: `ScreenUtility.cs` に `ScreenUtility` と `ScreenInfo`）。
- ファイルは `src/CommonUtil` の直下に置きます（フォルダ分けはしない）。名前空間は `CommonUtil` に統一します。
- 旧形式の csproj なので、ファイルを追加したら `CommonUtil.csproj` の `<Compile Include>` にも追加します。Visual Studio から追加すれば自動で登録されます。登録漏れは CI で検出します。
- テストは `tests/CommonUtil.Tests` に `ファイル名Tests.cs` としてファイルと 1 対 1 で作ります。同じファイルにある型のテストも、同じテスト ファイルに書きます（書き方は下の「テスト」を参照）。
- NuGet パッケージは使いません。外部のライブラリが必要な場合も、まずは標準ライブラリで実現できないか検討します。
- 公開するメンバーには XML ドキュメントコメントを書きます（無いとビルドが警告になり、CI ではエラーになります）。コメントは簡潔にし、詳しい説明はドキュメント（下の「ドキュメント」を参照）に書きます。
- ファイルごとにドキュメント（`ファイル名.md`）を作り、README の「収録クラス」の表からリンクします（下の「ドキュメント」を参照）。
- 文字コードは BOM 付き UTF-8、改行コードは CRLF です。
- クラスは**継承して使うことを前提**に作ります（下の「継承を前提にした設計」を参照）。
- 既存のメソッドなどの**仕様を変える場合は、利用者が気付けるように、そのままではビルドできない形で変えます**（例: メソッド名を変える）。同じ名前のまま動作だけを変えることはしません（下の「仕様変更の書き換え方」を参照）。
- 各 `.cs` ファイルは**ファイルごとにバージョンを付けて管理**し、変更点をドキュメント（`ファイル名.md`）の末尾の「更新履歴」に書きます（下の「バージョン管理と更新履歴」を参照）。

## ドキュメント

クラスの詳しい説明はソースコードのコメントではなく、`.cs` ファイルごとの Markdown ファイルに書きます。

| 項目 | ルール |
| --- | --- |
| ファイル | `.cs` ファイルと同じフォルダに、同じ名前で `.md` ファイルを作る（例: `StringUtility.cs` → `StringUtility.md`）。1 つの `.cs` ファイルに複数の型がある場合は、同じ `.md` ファイルに型ごとの見出し（`## 型名`）を作って説明する |
| 内容 | クラスの説明（何をするクラスか、前提や注意点）、メソッド・プロパティの説明（引数・戻り値の扱い、null や範囲外の場合の動作、投げる例外）、使用例。派生クラスで使える `protected` のメンバーと、継承して使う例も書く |
| README | 「収録クラス」の表の行（`.cs` ファイルごと）から、ドキュメントにリンクする。同じファイルにある型も内容の欄に書く |
| ソースコードのコメント | XML ドキュメントコメントは簡潔にする。`<summary>` は何をするかを 1 文で書き、`<param>`・`<returns>` も 1 文にする。`<remarks>`・`<example>`・`<exception>` は書かず、ドキュメントに書く。メソッドの中のコメントは、処理の理由を 1 行で書く |
| 更新 | クラスやメソッドを追加・変更したら、ドキュメントと README も更新する。`.cs` ファイルを変更したらバージョンを上げ、ドキュメントの末尾の「更新履歴」に変更点を書く（下の「バージョン管理と更新履歴」を参照）。ドキュメントが無い場合や README のリンクが無い場合、バージョンと更新履歴が揃っていない場合は CI（`scripts/Test-Docs.ps1`）がエラーにする |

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
| `.cs` ファイル | 1 行目（BOM の直後）に `// バージョン: 1.0.0（変更点は ファイル名.md の「更新履歴」を参照）` の形でバージョンを書く |
| ドキュメント | 「ソース:」の行の後に `バージョン: 1.0.0（変更点は末尾の「[更新履歴](#更新履歴)」を参照）` の形でバージョンを書き、ファイルの末尾に `## 更新履歴` の見出しと表（バージョン・日付・変更点）を置く。新しいバージョンを上に書く |
| 変更点の書き方 | 利用者が差し替えるときに必要な情報を書く。追加・変更・削除したメンバーの名前、仕様変更の場合は変更前と変更後の動作と移行先のメンバーを書く。日付は `yyyy-MM-dd` |
| 確認 | `.cs` ファイルのバージョン、ドキュメントのバージョン、更新履歴の表の先頭行のバージョンが同じかを CI（`scripts/Test-Docs.ps1`）で確認する |

例: `StringUtility.md` の末尾

```markdown
## 更新履歴

新しいバージョンを上に書きます。バージョンの付け方は README の「バージョン管理と更新履歴」を参照してください。

| バージョン | 日付 | 変更点 |
| --- | --- | --- |
| 2.0.0 | 2027-01-10 | 仕様変更: `Left` を `LeftOrEmpty` に変更（`Left` は使うとビルドエラーになる）。`Left` は `value` が null の場合に null を返していたが、`LeftOrEmpty` は空文字列を返す。 |
| 1.1.0 | 2026-12-20 | `Mid(string value, int start, int length)` を追加。 |
| 1.0.0 | 2026-12-17 | 更新履歴の記録を開始（この時点の内容を 1.0.0 とする）。 |
```

## ファイル単体で使える設計

ライブラリの `.cs` ファイルは、それぞれ単独でコピーして別のプロジェクトに追加しても使えるようにします。

| 対象 | ルール |
| --- | --- |
| 他のファイルへの依存 | ライブラリ内の他のファイルにある型やメソッドを使わない（`Guard` や `FileUtility` も使わない）。使ってよいのは .NET Framework 4.5 の標準ライブラリ（`System`・`System.Core`・`System.Drawing`・`System.Windows.Forms`）だけ |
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

## GitHub Actions

プルリクエストと `main` への push で、ビルド（C# 5.0、警告はエラー扱い。`app` のアプリも含む）とテスト、`CsvToMarkdown`・`CsvToPlantUml`・`ClipOpen` の動作確認を実行します。ランナーに .NET Framework 4.5 の Targeting Pack が無いため、CI でだけ NuGet から参照アセンブリを取得しています。実行結果の Artifacts から、ビルドしたライブラリ（`CommonUtil`）、アプリ（`Apps`）、テスト結果（`TestResults`）をダウンロードできます。
