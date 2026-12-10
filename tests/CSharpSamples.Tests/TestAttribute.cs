using System;

namespace CSharpSamples.Tests
{
    /// <summary>
    /// 引数なしのテスト メソッドであることを示す属性。
    /// </summary>
    [AttributeUsage(AttributeTargets.Method, AllowMultiple = false)]
    public sealed class TestAttribute : Attribute
    {
    }
}
