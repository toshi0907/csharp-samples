using System;

namespace CSharpSamples.Tests
{
    /// <summary>
    /// 各テストの実行後に、成否にかかわらず呼ぶメソッドであることを示す属性。
    /// </summary>
    [AttributeUsage(AttributeTargets.Method, AllowMultiple = false)]
    public sealed class TearDownAttribute : Attribute
    {
    }
}
