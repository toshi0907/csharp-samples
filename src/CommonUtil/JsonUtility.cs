// バージョン: 2.0.0（変更点は doc/src/JsonUtility/index.html の「更新履歴」を参照）

using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;

namespace CommonUtil
{
    /// <summary>
    /// JSON の変換、値の取り出し、ファイルの読み書きを行うメソッドを提供します。
    /// </summary>
    public class JsonUtility
    {
        /// <summary>
        /// 整形するときの 1 段分のインデントです。
        /// </summary>
        protected const string IndentText = "  ";

        /// <summary>
        /// 派生クラスから呼び出される初期化処理です。
        /// </summary>
        protected JsonUtility()
        {
        }

        /// <summary>
        /// 値を改行の無い JSON に変換します。
        /// </summary>
        /// <param name="value">変換する値。</param>
        /// <returns>JSON の文字列。</returns>
        public static string Serialize(object value)
        {
            return Serialize(value, false);
        }

        /// <summary>
        /// 値を、整形するかどうかを指定して JSON に変換します。
        /// </summary>
        /// <param name="value">変換する値。</param>
        /// <param name="indented">インデントと改行を付ける場合は true。</param>
        /// <returns>JSON の文字列。</returns>
        public static string Serialize(object value, bool indented)
        {
            string json = CreateSerializer().Serialize(value);
            return indented ? Indent(json) : json;
        }

        /// <summary>
        /// JSON を指定した型の値に変換します。
        /// </summary>
        /// <typeparam name="T">変換先の型。</typeparam>
        /// <param name="json">JSON の文字列。</param>
        /// <returns>変換した値。</returns>
        public static T Deserialize<T>(string json)
        {
            ThrowIfNull(json, "json");

            // JavaScriptSerializer は空の文字列を null として読み込むため、先に確認する
            if (string.IsNullOrWhiteSpace(json))
            {
                throw new FormatException("JSON が空です。");
            }

            try
            {
                JavaScriptSerializer serializer = CreateSerializer();
                return typeof(T) == typeof(object) ? (T)serializer.DeserializeObject(json) : serializer.Deserialize<T>(json);
            }
            catch (Exception)
            {
                // 失敗の内容によって例外の型が異なる（Exception 型そのものの場合もある）ため、1 つの型に揃える。
                // 元の例外のメッセージには JSON の内容が入ることがあるため、メッセージにも InnerException にも残さない
                throw new FormatException("JSON を " + typeof(T).FullName + " に変換できません。");
            }
        }

        /// <summary>
        /// JSON を、例外を投げずに指定した型の値に変換します。
        /// </summary>
        /// <typeparam name="T">変換先の型。</typeparam>
        /// <param name="json">JSON の文字列。</param>
        /// <param name="value">変換した値。失敗した場合は型の既定値。</param>
        /// <returns>変換できた場合は true。</returns>
        public static bool TryDeserialize<T>(string json, out T value)
        {
            value = default(T);
            if (json == null)
            {
                return false;
            }

            try
            {
                value = Deserialize<T>(json);
                return true;
            }
            catch (FormatException)
            {
                return false;
            }
        }

        /// <summary>
        /// 型を決めずに JSON を読み込みます。
        /// </summary>
        /// <param name="json">JSON の文字列。</param>
        /// <returns>読み込んだ値。</returns>
        public static object Parse(string json)
        {
            return Deserialize<object>(json);
        }

        /// <summary>
        /// 型を決めずに、例外を投げずに JSON を読み込みます。
        /// </summary>
        /// <param name="json">JSON の文字列。</param>
        /// <param name="root">読み込んだ値。失敗した場合は null。</param>
        /// <returns>読み込めた場合は true。</returns>
        public static bool TryParse(string json, out object root)
        {
            return TryDeserialize<object>(json, out root);
        }

        /// <summary>
        /// 読み込んだ JSON から、パスで指定した値を取り出します。
        /// </summary>
        /// <typeparam name="T">取り出す値の型。</typeparam>
        /// <param name="root"><see cref="Parse"/> などで読み込んだ値。</param>
        /// <param name="path"><c>a.b[0]</c> の形式のパス。</param>
        /// <returns>取り出した値。</returns>
        public static T GetValue<T>(object root, string path)
        {
            object found;
            if (!TryFind(root, path, out found))
            {
                throw new KeyNotFoundException("JSON に値がありません: " + path);
            }

            T value;
            if (!TryConvert(found, out value))
            {
                throw new FormatException("JSON の値を " + typeof(T).FullName + " に変換できません: " + path);
            }

            return value;
        }

        /// <summary>
        /// 読み込んだ JSON から、パスで指定した値を取り出し、取り出せない場合は既定値を返します。
        /// </summary>
        /// <typeparam name="T">取り出す値の型。</typeparam>
        /// <param name="root"><see cref="Parse"/> などで読み込んだ値。</param>
        /// <param name="path"><c>a.b[0]</c> の形式のパス。</param>
        /// <param name="defaultValue">取り出せない場合に返す値。</param>
        /// <returns>取り出した値、または既定値。</returns>
        public static T GetValue<T>(object root, string path, T defaultValue)
        {
            T value;
            return TryGetValue(root, path, out value) ? value : defaultValue;
        }

        /// <summary>
        /// 読み込んだ JSON から、パスで指定した値を取り出せるか試みます。
        /// </summary>
        /// <typeparam name="T">取り出す値の型。</typeparam>
        /// <param name="root"><see cref="Parse"/> などで読み込んだ値。</param>
        /// <param name="path"><c>a.b[0]</c> の形式のパス。</param>
        /// <param name="value">取り出した値。失敗した場合は型の既定値。</param>
        /// <returns>取り出せた場合は true。</returns>
        public static bool TryGetValue<T>(object root, string path, out T value)
        {
            object found;
            if (!TryFind(root, path, out found))
            {
                value = default(T);
                return false;
            }

            return TryConvert(found, out value);
        }

        /// <summary>
        /// JSON をインデントと改行付きに整形します。
        /// </summary>
        /// <param name="json">JSON の文字列。</param>
        /// <returns>整形した JSON の文字列。</returns>
        public static string Format(string json)
        {
            Parse(json);
            return Indent(json);
        }

        /// <summary>
        /// UTF-8 の JSON ファイルを読み込み、指定した型の値に変換します。
        /// </summary>
        /// <typeparam name="T">変換先の型。</typeparam>
        /// <param name="path">ファイルのパス。</param>
        /// <returns>変換した値。</returns>
        public static T ReadFile<T>(string path)
        {
            ThrowIfNullOrEmpty(path, "path");
            return Deserialize<T>(File.ReadAllText(path, Encoding.UTF8));
        }

        /// <summary>
        /// UTF-8 の JSON ファイルを、読み込みの失敗で例外を投げずに指定した型の値に変換します。
        /// </summary>
        /// <typeparam name="T">変換先の型。</typeparam>
        /// <param name="path">ファイルのパス。</param>
        /// <param name="value">変換した値。失敗した場合は型の既定値。</param>
        /// <returns>読み込んで変換できた場合は true。</returns>
        public static bool TryReadFile<T>(string path, out T value)
        {
            ThrowIfNullOrEmpty(path, "path");
            value = default(T);
            string json;
            try
            {
                json = File.ReadAllText(path, Encoding.UTF8);
            }
            catch (IOException)
            {
                return false;
            }
            catch (UnauthorizedAccessException)
            {
                return false;
            }

            return TryDeserialize(json, out value);
        }

        /// <summary>
        /// 値を改行の無い JSON に変換し、UTF-8（BOM なし）でファイルに保存します。
        /// </summary>
        /// <param name="path">保存先のパス。</param>
        /// <param name="value">保存する値。</param>
        public static void WriteFile(string path, object value)
        {
            WriteFile(path, value, false);
        }

        /// <summary>
        /// 値を、整形するかどうかを指定して JSON に変換し、UTF-8（BOM なし）でファイルに保存します。
        /// </summary>
        /// <param name="path">保存先のパス。</param>
        /// <param name="value">保存する値。</param>
        /// <param name="indented">インデントと改行を付ける場合は true。</param>
        public static void WriteFile(string path, object value, bool indented)
        {
            ThrowIfNullOrEmpty(path, "path");

            // 変換に失敗したときに元のファイルを壊さないよう、ファイルを開く前に変換する
            string json = Serialize(value, indented);
            string fullPath = Path.GetFullPath(path);
            string directory = Path.GetDirectoryName(fullPath);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            File.WriteAllText(fullPath, json, new UTF8Encoding(false));
        }

        /// <summary>
        /// サイズの上限を外した <see cref="JavaScriptSerializer"/> を作成します。
        /// </summary>
        /// <returns>作成したシリアライザー。</returns>
        protected static JavaScriptSerializer CreateSerializer()
        {
            return new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
        }

        /// <summary>
        /// 正しい JSON にインデントと改行を付けます。
        /// </summary>
        /// <param name="json">JSON の文字列。</param>
        /// <returns>整形した JSON の文字列。</returns>
        protected static string Indent(string json)
        {
            ThrowIfNull(json, "json");
            var result = new StringBuilder(json.Length * 2);
            int depth = 0;
            char quote = '\0';
            for (int i = 0; i < json.Length; i++)
            {
                char c = json[i];
                if (quote != '\0')
                {
                    result.Append(c);
                    if (c == '\\' && i + 1 < json.Length)
                    {
                        i++;
                        result.Append(json[i]);
                    }
                    else if (c == quote)
                    {
                        quote = '\0';
                    }

                    continue;
                }

                if (char.IsWhiteSpace(c))
                {
                    continue;
                }

                switch (c)
                {
                    case '"':
                    case '\'':
                        quote = c;
                        result.Append(c);
                        break;
                    case '{':
                    case '[':
                        result.Append(c);
                        int next = i + 1;
                        while (next < json.Length && char.IsWhiteSpace(json[next]))
                        {
                            next++;
                        }

                        if (next < json.Length && (json[next] == '}' || json[next] == ']'))
                        {
                            // 空のオブジェクトと配列は {} と [] のままにする
                            result.Append(json[next]);
                            i = next;
                        }
                        else
                        {
                            depth++;
                            AppendNewLine(result, depth);
                        }

                        break;
                    case '}':
                    case ']':
                        depth--;
                        AppendNewLine(result, depth);
                        result.Append(c);
                        break;
                    case ',':
                        result.Append(c);
                        AppendNewLine(result, depth);
                        break;
                    case ':':
                        result.Append(": ");
                        break;
                    default:
                        result.Append(c);
                        break;
                }
            }

            return result.ToString();
        }

        /// <summary>
        /// パスをキー（文字列）と番号（整数）に分けます。
        /// </summary>
        /// <param name="path"><c>a.b[0]</c> の形式のパス。</param>
        /// <returns>キーと番号の一覧。</returns>
        protected static IList<object> SplitPath(string path)
        {
            ThrowIfNullOrEmpty(path, "path");
            var segments = new List<object>();
            int position = 0;
            while (position < path.Length)
            {
                if (path[position] == '[')
                {
                    int close = path.IndexOf(']', position);
                    int index;
                    if (close < 0 || !int.TryParse(path.Substring(position + 1, close - position - 1), NumberStyles.None, CultureInfo.InvariantCulture, out index))
                    {
                        throw CreatePathException(path);
                    }

                    segments.Add(index);
                    position = close + 1;
                    continue;
                }

                if (segments.Count > 0)
                {
                    if (path[position] != '.')
                    {
                        throw CreatePathException(path);
                    }

                    position++;
                }

                int end = path.IndexOfAny(new[] { '.', '[', ']' }, position);
                if (end < 0)
                {
                    end = path.Length;
                }

                if (end == position)
                {
                    throw CreatePathException(path);
                }

                segments.Add(path.Substring(position, end - position));
                position = end;
            }

            return segments;
        }

        /// <summary>
        /// パスで指定した値を、変換せずに探します。
        /// </summary>
        /// <param name="root">読み込んだ値。</param>
        /// <param name="path"><c>a.b[0]</c> の形式のパス。</param>
        /// <param name="value">見つかった値。無い場合は null。</param>
        /// <returns>見つかった場合は true。</returns>
        protected static bool TryFind(object root, string path, out object value)
        {
            value = null;
            object current = root;
            foreach (object segment in SplitPath(path))
            {
                var key = segment as string;
                if (key != null)
                {
                    var members = current as IDictionary<string, object>;
                    if (members == null || !members.TryGetValue(key, out current))
                    {
                        return false;
                    }
                }
                else
                {
                    var items = current as IList;
                    int index = (int)segment;
                    if (items == null || index >= items.Count)
                    {
                        return false;
                    }

                    current = items[index];
                }
            }

            value = current;
            return true;
        }

        /// <summary>
        /// 読み込んだ値を指定した型に変換できるか試みます。
        /// </summary>
        /// <typeparam name="T">変換先の型。</typeparam>
        /// <param name="source">読み込んだ値。</param>
        /// <param name="value">変換した値。失敗した場合は型の既定値。</param>
        /// <returns>変換できた場合は true。</returns>
        protected static bool TryConvert<T>(object source, out T value)
        {
            value = default(T);
            if (source == null)
            {
                // null は、参照型と null 許容型にだけ変換できる
                return default(T) == null;
            }

            if (source is T)
            {
                value = (T)source;
                return true;
            }

            try
            {
                value = CreateSerializer().ConvertToType<T>(source);
                return true;
            }
            catch (Exception)
            {
                // 変換の失敗は Exception 型そのもので投げられることがあるため、型を絞れない
                return false;
            }
        }

        /// <summary>
        /// 改行とインデントを追加します。
        /// </summary>
        private static void AppendNewLine(StringBuilder builder, int depth)
        {
            builder.Append(Environment.NewLine);
            for (int i = 0; i < depth; i++)
            {
                builder.Append(IndentText);
            }
        }

        /// <summary>
        /// パスの形式が正しくないことを表す例外を作成します。
        /// </summary>
        private static ArgumentException CreatePathException(string path)
        {
            return new ArgumentException("パスの形式が正しくありません: " + path, "path");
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
    }
}
