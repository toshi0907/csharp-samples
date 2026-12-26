// バージョン: 1.0.1（変更点は doc/src/IniFile/index.html の「更新履歴」を参照）

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace CommonUtil
{
    /// <summary>
    /// INI 形式の設定ファイルを読み書きします。
    /// </summary>
    public class IniFile
    {
        private readonly List<IniLine> lines = new List<IniLine>();
        private Encoding encoding = new UTF8Encoding(false);
        private string newLine = Environment.NewLine;

        /// <summary>
        /// 空の設定でインスタンスを初期化します。
        /// </summary>
        public IniFile()
        {
        }

        /// <summary>
        /// 行の種類を表します。
        /// </summary>
        private enum IniLineKind
        {
            Blank,
            Comment,
            Section,
            Key,
            Other
        }

        /// <summary>
        /// 保存に使う文字コードを取得または設定します。
        /// </summary>
        public virtual Encoding Encoding
        {
            get
            {
                return encoding;
            }

            set
            {
                ThrowIfNull(value, "value");
                encoding = value;
            }
        }

        /// <summary>
        /// UTF-8 のファイルを読み込みます。
        /// </summary>
        /// <param name="path">ファイルのパス。</param>
        /// <returns>読み込んだ設定。</returns>
        public static IniFile Load(string path)
        {
            return Load(path, new UTF8Encoding(false));
        }

        /// <summary>
        /// 文字コードを指定してファイルを読み込みます。
        /// </summary>
        /// <param name="path">ファイルのパス。</param>
        /// <param name="encoding">文字コード。</param>
        /// <returns>読み込んだ設定。</returns>
        public static IniFile Load(string path, Encoding encoding)
        {
            return Load(path, encoding, () => new IniFile());
        }

        /// <summary>
        /// 現在の文字コードでファイルに保存します。
        /// </summary>
        /// <param name="path">保存先のパス。</param>
        public virtual void Save(string path)
        {
            ThrowIfNullOrEmpty(path, "path");
            WriteFile(path, GetText(), Encoding);
        }

        /// <summary>
        /// 文字コードを指定してファイルに保存します。
        /// </summary>
        /// <param name="path">保存先のパス。</param>
        /// <param name="encoding">文字コード。</param>
        public virtual void Save(string path, Encoding encoding)
        {
            ThrowIfNullOrEmpty(path, "path");
            ThrowIfNull(encoding, "encoding");
            WriteFile(path, GetText(), encoding);
            Encoding = encoding;
        }

        /// <summary>
        /// セクション名の一覧を返します。
        /// </summary>
        /// <returns>ファイルに書かれている順のセクション名。</returns>
        public virtual IList<string> GetSectionNames()
        {
            var names = new List<string>();
            var found = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (IniLine line in lines)
            {
                bool isNamedSection = line.Kind == IniLineKind.Section && line.Section.Length > 0;
                if ((isNamedSection || line.Kind == IniLineKind.Key) && found.Add(line.Section))
                {
                    names.Add(line.Section);
                }
            }

            return names;
        }

        /// <summary>
        /// セクションにあるキーの一覧を返します。
        /// </summary>
        /// <param name="section">セクション名。</param>
        /// <returns>ファイルに書かれている順のキー。</returns>
        public virtual IList<string> GetKeys(string section)
        {
            ThrowIfNull(section, "section");
            var keys = new List<string>();
            var found = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (IniLine line in lines)
            {
                if (line.Kind == IniLineKind.Key && IsSameName(line.Section, section) && found.Add(line.Key))
                {
                    keys.Add(line.Key);
                }
            }

            return keys;
        }

        /// <summary>
        /// セクションがあるかどうかを返します。
        /// </summary>
        /// <param name="section">セクション名。</param>
        /// <returns>セクションがある場合は true。</returns>
        public virtual bool ContainsSection(string section)
        {
            ThrowIfNull(section, "section");
            foreach (string name in GetSectionNames())
            {
                if (IsSameName(name, section))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// キーがあるかどうかを返します。
        /// </summary>
        /// <param name="section">セクション名。</param>
        /// <param name="key">キー。</param>
        /// <returns>キーがある場合は true。</returns>
        public virtual bool ContainsKey(string section, string key)
        {
            string value;
            return TryGetValue(section, key, out value);
        }

        /// <summary>
        /// 文字列の値を取得します。
        /// </summary>
        /// <param name="section">セクション名。</param>
        /// <param name="key">キー。</param>
        /// <param name="defaultValue">キーが無い場合に返す値。</param>
        /// <returns>キーの値。</returns>
        public virtual string GetString(string section, string key, string defaultValue)
        {
            string value;
            return TryGetValue(section, key, out value) ? value : defaultValue;
        }

        /// <summary>
        /// 32 ビット整数の値を取得します。
        /// </summary>
        /// <param name="section">セクション名。</param>
        /// <param name="key">キー。</param>
        /// <param name="defaultValue">キーが無い場合や変換できない場合に返す値。</param>
        /// <returns>キーの値。</returns>
        public virtual int GetInt32(string section, string key, int defaultValue)
        {
            string text;
            int value;
            return TryGetValue(section, key, out text)
                && int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out value) ? value : defaultValue;
        }

        /// <summary>
        /// 64 ビット整数の値を取得します。
        /// </summary>
        /// <param name="section">セクション名。</param>
        /// <param name="key">キー。</param>
        /// <param name="defaultValue">キーが無い場合や変換できない場合に返す値。</param>
        /// <returns>キーの値。</returns>
        public virtual long GetInt64(string section, string key, long defaultValue)
        {
            string text;
            long value;
            return TryGetValue(section, key, out text)
                && long.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out value) ? value : defaultValue;
        }

        /// <summary>
        /// 倍精度浮動小数点数の値を取得します。
        /// </summary>
        /// <param name="section">セクション名。</param>
        /// <param name="key">キー。</param>
        /// <param name="defaultValue">キーが無い場合や変換できない場合に返す値。</param>
        /// <returns>キーの値。</returns>
        public virtual double GetDouble(string section, string key, double defaultValue)
        {
            string text;
            double value;
            return TryGetValue(section, key, out text)
                && double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value) ? value : defaultValue;
        }

        /// <summary>
        /// 真偽値の値を取得します。
        /// </summary>
        /// <param name="section">セクション名。</param>
        /// <param name="key">キー。</param>
        /// <param name="defaultValue">キーが無い場合や変換できない場合に返す値。</param>
        /// <returns>キーの値。</returns>
        public virtual bool GetBoolean(string section, string key, bool defaultValue)
        {
            string text;
            bool value;
            return TryGetValue(section, key, out text) && TryParseBoolean(text, out value) ? value : defaultValue;
        }

        /// <summary>
        /// 文字列の値を設定します。
        /// </summary>
        /// <param name="section">セクション名。</param>
        /// <param name="key">キー。</param>
        /// <param name="value">設定する値。</param>
        public virtual void SetString(string section, string key, string value)
        {
            ThrowIfInvalidSection(section);
            ThrowIfInvalidKey(key);
            ThrowIfNull(value, "value");
            ThrowIfContainsNewLine(value, "value");

            IniLine line = FindKey(section, key);
            if (line == null)
            {
                InsertLine(GetInsertIndex(section), ParseLine(key + "=" + QuoteValue(value), section));
            }
            else if (line.Value != value)
            {
                // キーの表記や「=」の前後の空白は元のまま残す
                line.Text = line.Text.Substring(0, line.ValueStart) + QuoteValue(value);
                line.Value = value;
            }
        }

        /// <summary>
        /// 32 ビット整数の値を設定します。
        /// </summary>
        /// <param name="section">セクション名。</param>
        /// <param name="key">キー。</param>
        /// <param name="value">設定する値。</param>
        public virtual void SetInt32(string section, string key, int value)
        {
            SetString(section, key, value.ToString(CultureInfo.InvariantCulture));
        }

        /// <summary>
        /// 64 ビット整数の値を設定します。
        /// </summary>
        /// <param name="section">セクション名。</param>
        /// <param name="key">キー。</param>
        /// <param name="value">設定する値。</param>
        public virtual void SetInt64(string section, string key, long value)
        {
            SetString(section, key, value.ToString(CultureInfo.InvariantCulture));
        }

        /// <summary>
        /// 倍精度浮動小数点数の値を設定します。
        /// </summary>
        /// <param name="section">セクション名。</param>
        /// <param name="key">キー。</param>
        /// <param name="value">設定する値。</param>
        public virtual void SetDouble(string section, string key, double value)
        {
            string text = value.ToString("R", CultureInfo.InvariantCulture);
            double parsed;

            // 「R」でも元の値に戻らない場合があるため、確認して桁数の多い書式に切り替える
            if (!double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out parsed) || !parsed.Equals(value))
            {
                text = value.ToString("G17", CultureInfo.InvariantCulture);
            }

            SetString(section, key, text);
        }

        /// <summary>
        /// 真偽値の値を設定します。
        /// </summary>
        /// <param name="section">セクション名。</param>
        /// <param name="key">キー。</param>
        /// <param name="value">設定する値。</param>
        public virtual void SetBoolean(string section, string key, bool value)
        {
            SetString(section, key, value ? "true" : "false");
        }

        /// <summary>
        /// キーを削除します。
        /// </summary>
        /// <param name="section">セクション名。</param>
        /// <param name="key">キー。</param>
        /// <returns>削除した場合は true。</returns>
        public virtual bool RemoveKey(string section, string key)
        {
            ThrowIfNull(section, "section");
            ThrowIfNullOrEmpty(key, "key");
            return lines.RemoveAll(line => IsKeyLine(line, section, key)) > 0;
        }

        /// <summary>
        /// セクションを、中のキーも含めて削除します。
        /// </summary>
        /// <param name="section">セクション名。</param>
        /// <returns>削除した場合は true。</returns>
        public virtual bool RemoveSection(string section)
        {
            ThrowIfNull(section, "section");
            if (section.Length == 0)
            {
                // 見出しが無くファイル全体の説明と区別できないため、キーの行だけを削除する
                return lines.RemoveAll(line => line.Kind == IniLineKind.Key && line.Section.Length == 0) > 0;
            }

            bool removed = false;
            int start = FindSection(section, 0);
            while (start >= 0)
            {
                int end = FindSectionEnd(start + 1);

                // 次の見出しの直前に続くコメントは、次のセクションの説明とみなして残す
                while (end < lines.Count && end - 1 > start && lines[end - 1].Kind == IniLineKind.Comment)
                {
                    end--;
                }

                lines.RemoveRange(start, end - start);
                removed = true;
                start = FindSection(section, start);
            }

            return removed;
        }

        /// <summary>
        /// 派生クラスのインスタンスを作成し、ファイルを読み込みます。
        /// </summary>
        /// <typeparam name="T">作成するクラス。</typeparam>
        /// <param name="path">ファイルのパス。</param>
        /// <param name="encoding">文字コード。</param>
        /// <param name="factory">インスタンスを作成する処理。</param>
        /// <returns>読み込んだ設定。</returns>
        protected static T Load<T>(string path, Encoding encoding, Func<T> factory)
            where T : IniFile
        {
            ThrowIfNullOrEmpty(path, "path");
            ThrowIfNull(encoding, "encoding");
            ThrowIfNull(factory, "factory");

            string text;
            Encoding actualEncoding;
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (var reader = new StreamReader(stream, encoding, true))
            {
                text = reader.ReadToEnd();

                // BOM から判定した文字コードは、読み込んだ後に取得できる
                actualEncoding = reader.CurrentEncoding;
            }

            T file = factory();
            file.Encoding = actualEncoding;
            file.SetText(text);
            return file;
        }

        /// <summary>
        /// 値を取得します。
        /// </summary>
        /// <param name="section">セクション名。</param>
        /// <param name="key">キー。</param>
        /// <param name="value">キーの値。キーが無い場合は null。</param>
        /// <returns>キーがある場合は true。</returns>
        protected virtual bool TryGetValue(string section, string key, out string value)
        {
            ThrowIfNull(section, "section");
            ThrowIfNullOrEmpty(key, "key");
            IniLine line = FindKey(section, key);
            value = line == null ? null : line.Value;
            return line != null;
        }

        /// <summary>
        /// INI 形式の文字列を解析し、現在の内容と置き換えます。
        /// </summary>
        /// <param name="text">INI 形式の文字列。</param>
        protected virtual void SetText(string text)
        {
            ThrowIfNull(text, "text");
            lines.Clear();
            newLine = null;
            string section = string.Empty;
            int start = 0;
            while (start < text.Length)
            {
                int end = text.IndexOfAny(new[] { '\r', '\n' }, start);
                int next;
                if (end < 0)
                {
                    end = text.Length;
                    next = end;
                }
                else
                {
                    next = text[end] == '\r' && end + 1 < text.Length && text[end + 1] == '\n' ? end + 2 : end + 1;
                }

                IniLine line = ParseLine(text.Substring(start, end - start), section);
                line.NewLine = text.Substring(end, next - end);
                if (newLine == null && line.NewLine.Length > 0)
                {
                    newLine = line.NewLine;
                }

                section = line.Section;
                lines.Add(line);
                start = next;
            }

            newLine = newLine ?? Environment.NewLine;
        }

        /// <summary>
        /// 現在の内容を INI 形式の文字列で返します。
        /// </summary>
        /// <returns>ファイルに保存する文字列。</returns>
        protected virtual string GetText()
        {
            var builder = new StringBuilder();
            foreach (IniLine line in lines)
            {
                builder.Append(line.Text).Append(line.NewLine);
            }

            return builder.ToString();
        }

        /// <summary>
        /// 一時ファイルに書き込んでから置き換えて、ファイルを保存します。
        /// </summary>
        /// <param name="path">保存先のパス。</param>
        /// <param name="text">書き込む文字列。</param>
        /// <param name="encoding">文字コード。</param>
        protected virtual void WriteFile(string path, string text, Encoding encoding)
        {
            string fullPath = Path.GetFullPath(path);
            Directory.CreateDirectory(Path.GetDirectoryName(fullPath));
            string tempPath = fullPath + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllText(tempPath, text, encoding);
                if (File.Exists(fullPath))
                {
                    File.Replace(tempPath, fullPath, null);
                }
                else
                {
                    File.Move(tempPath, fullPath);
                }
            }
            finally
            {
                if (File.Exists(tempPath))
                {
                    File.Delete(tempPath);
                }
            }
        }

        /// <summary>
        /// 文字列を真偽値に変換します。
        /// </summary>
        /// <param name="text">変換する文字列。</param>
        /// <param name="value">変換した値。</param>
        /// <returns>変換できた場合は true。</returns>
        protected virtual bool TryParseBoolean(string text, out bool value)
        {
            ThrowIfNull(text, "text");
            switch (text.Trim().ToLowerInvariant())
            {
                case "true":
                case "yes":
                case "on":
                case "1":
                    value = true;
                    return true;
                case "false":
                case "no":
                case "off":
                case "0":
                    value = false;
                    return true;
                default:
                    value = false;
                    return false;
            }
        }

        /// <summary>
        /// 1 行を解析します。
        /// </summary>
        private static IniLine ParseLine(string text, string section)
        {
            var line = new IniLine { Text = text, Section = section, Kind = IniLineKind.Other, NewLine = string.Empty };
            string trimmed = text.Trim();
            if (trimmed.Length == 0)
            {
                line.Kind = IniLineKind.Blank;
                return line;
            }

            if (trimmed[0] == ';' || trimmed[0] == '#')
            {
                line.Kind = IniLineKind.Comment;
                return line;
            }

            int close = trimmed.IndexOf(']');
            if (trimmed[0] == '[' && close > 0)
            {
                line.Kind = IniLineKind.Section;
                line.Section = trimmed.Substring(1, close - 1).Trim();
                return line;
            }

            int equal = text.IndexOf('=');
            string key = equal < 0 ? string.Empty : text.Substring(0, equal).Trim();
            if (key.Length > 0)
            {
                line.Kind = IniLineKind.Key;
                line.Key = key;
                line.ValueStart = equal + 1;
                while (line.ValueStart < text.Length && char.IsWhiteSpace(text[line.ValueStart]))
                {
                    line.ValueStart++;
                }

                line.Value = UnquoteValue(text.Substring(line.ValueStart).Trim());
            }

            return line;
        }

        /// <summary>
        /// 読み込んだときに元の値に戻るよう、必要な場合だけ値を引用符で囲みます。
        /// </summary>
        private static string QuoteValue(string value)
        {
            bool needsQuote = value.Trim().Length != value.Length || IsQuoted(value);
            return needsQuote ? "\"" + value + "\"" : value;
        }

        /// <summary>
        /// 値全体を囲む引用符を取り除きます。
        /// </summary>
        private static string UnquoteValue(string value)
        {
            return IsQuoted(value) ? value.Substring(1, value.Length - 2) : value;
        }

        /// <summary>
        /// 値全体が引用符で囲まれているかどうかを返します。
        /// </summary>
        private static bool IsQuoted(string value)
        {
            return value.Length >= 2 && value[0] == '"' && value[value.Length - 1] == '"';
        }

        /// <summary>
        /// セクション名やキーが同じかどうかを、大文字と小文字を区別せずに返します。
        /// </summary>
        private static bool IsSameName(string left, string right)
        {
            return string.Equals(left, right, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// 指定したキーの行かどうかを返します。
        /// </summary>
        private static bool IsKeyLine(IniLine line, string section, string key)
        {
            return line.Kind == IniLineKind.Key && IsSameName(line.Section, section) && IsSameName(line.Key, key);
        }

        /// <summary>
        /// ファイルに書けないセクション名の場合に例外を投げます。
        /// </summary>
        private static void ThrowIfInvalidSection(string section)
        {
            ThrowIfNull(section, "section");
            ThrowIfContainsNewLine(section, "section");
            if (section.Trim().Length != section.Length || section.IndexOf(']') >= 0)
            {
                throw new ArgumentException("セクション名の前後の空白と「]」は指定できません。", "section");
            }
        }

        /// <summary>
        /// ファイルに書けないキーの場合に例外を投げます。
        /// </summary>
        private static void ThrowIfInvalidKey(string key)
        {
            ThrowIfNullOrEmpty(key, "key");
            ThrowIfContainsNewLine(key, "key");
            if (key.Trim().Length != key.Length || key.IndexOf('=') >= 0 || ";#[".IndexOf(key[0]) >= 0)
            {
                throw new ArgumentException("キーの前後の空白、「=」、先頭の「;」「#」「[」は指定できません。", "key");
            }
        }

        /// <summary>
        /// 文字列が改行を含む場合に例外を投げます。
        /// </summary>
        private static void ThrowIfContainsNewLine(string value, string paramName)
        {
            if (value.IndexOfAny(new[] { '\r', '\n' }) >= 0)
            {
                throw new ArgumentException("改行を含む文字列は指定できません。", paramName);
            }
        }

        /// <summary>
        /// 値が null の場合に <see cref="ArgumentNullException"/> を投げます。
        /// </summary>
        private static void ThrowIfNull(object value, string paramName)
        {
            if (value == null)
            {
                throw new ArgumentNullException(paramName);
            }
        }

        /// <summary>
        /// 文字列が null または空文字列の場合に例外を投げます。
        /// </summary>
        private static void ThrowIfNullOrEmpty(string value, string paramName)
        {
            ThrowIfNull(value, paramName);
            if (value.Length == 0)
            {
                throw new ArgumentException("空文字列は指定できません。", paramName);
            }
        }

        /// <summary>
        /// 指定したキーの最初の行を返します。無い場合は null を返します。
        /// </summary>
        private IniLine FindKey(string section, string key)
        {
            return lines.Find(line => IsKeyLine(line, section, key));
        }

        /// <summary>
        /// 指定した位置以降で、セクションの見出しの位置を返します。無い場合は -1 を返します。
        /// </summary>
        private int FindSection(string section, int startIndex)
        {
            return lines.FindIndex(startIndex, line => line.Kind == IniLineKind.Section && IsSameName(line.Section, section));
        }

        /// <summary>
        /// 指定した位置以降で、次の見出しの位置（無い場合は行数）を返します。
        /// </summary>
        private int FindSectionEnd(int startIndex)
        {
            int index = lines.FindIndex(startIndex, line => line.Kind == IniLineKind.Section);
            return index < 0 ? lines.Count : index;
        }

        /// <summary>
        /// 新しいキーを追加する位置を返します。セクションが無い場合は末尾に見出しを追加します。
        /// </summary>
        private int GetInsertIndex(string section)
        {
            int start = 0;
            if (section.Length > 0)
            {
                int header = FindSection(section, 0);
                if (header < 0)
                {
                    if (lines.Count > 0 && lines[lines.Count - 1].Kind != IniLineKind.Blank)
                    {
                        InsertLine(lines.Count, ParseLine(string.Empty, section));
                    }

                    InsertLine(lines.Count, ParseLine("[" + section + "]", section));
                    return lines.Count;
                }

                start = header + 1;
            }

            // 後にあるコメントや空行は次のセクションのものかもしれないため、最後のキーの直後に追加する
            for (int i = FindSectionEnd(start) - 1; i >= start; i--)
            {
                if (lines[i].Kind == IniLineKind.Key)
                {
                    return i + 1;
                }
            }

            return start;
        }

        /// <summary>
        /// 行を追加します。
        /// </summary>
        private void InsertLine(int index, IniLine line)
        {
            // 末尾に改行が無いファイルで、前の行とつながらないようにする
            if (index > 0 && lines[index - 1].NewLine.Length == 0)
            {
                lines[index - 1].NewLine = newLine;
            }

            line.NewLine = newLine;
            lines.Insert(index, line);
        }

        /// <summary>
        /// ファイルの 1 行を表します。
        /// </summary>
        private class IniLine
        {
            public IniLineKind Kind { get; set; }

            // 改行を除いた行の内容。変更していない行はそのまま保存する
            public string Text { get; set; }

            public string NewLine { get; set; }

            public string Section { get; set; }

            public string Key { get; set; }

            public string Value { get; set; }

            public int ValueStart { get; set; }
        }
    }
}
