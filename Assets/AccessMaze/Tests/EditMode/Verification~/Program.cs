using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using NUnit.Framework.Api;
using NUnit.Framework.Internal;

internal static class Program
{
    private static int Main(string[] args)
    {
        // 使用 Unity 自带的 NUnit 执行相同测试，验证器目录不会被 Unity 导入。
        var runner = new NUnitTestAssemblyRunner(new DefaultTestAssemblyBuilder());
        runner.Load(Assembly.GetExecutingAssembly(), new Dictionary<string, object>());
        var result = runner.Run(TestListener.NULL, TestFilter.Empty);
        var totalCount = result.PassCount + result.FailCount + result.SkipCount + result.InconclusiveCount;
        if (args.Length > 0)
            File.WriteAllText(args[0], result.ToXml(true).OuterXml);
        Console.WriteLine($"测试总数：{totalCount}，通过：{result.PassCount}，失败：{result.FailCount}");
        return result.FailCount == 0 && totalCount > 0 ? 0 : 1;
    }
}
