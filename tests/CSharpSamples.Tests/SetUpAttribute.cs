using System;

namespace CSharpSamples.Tests
{
    /// <summary>
    /// 各テストの実行前に呼ぶメソッドであることを示す属性。
    /// </summary>
    [AttributeUsage(AttributeTargets.Method, AllowMultiple = false)]
    public sealed class SetUpAttribute : Attribute
    {
    }
}
