namespace HelloForms
{
    public static class Greeter
    {
        public static string Greet(string name)
        {
            return string.IsNullOrWhiteSpace(name)
                ? "名前を入力してください。"
                : "こんにちは、" + name.Trim() + "さん！";
        }
    }
}
