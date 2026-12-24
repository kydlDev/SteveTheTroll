// ReturnNameRulesTests.cs - A variable that holds a returned value is named after what it holds (user 2026-12-11: ...

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace SteveTheTroll.Tests.Integration;

/// <summary>
///     A variable that holds a returned value is named after what it holds (user 2026-12-11: "return variables should
///     state what is being returned, not the row in the code ... no such things are allowed"). A name that only repeats
///     the source row, the generated returnedAt plus a number, is never allowed in src or tests.
/// </summary>
[TestFixture]
public class ReturnNameRulesTests
{
    private static readonly Regex RowName = new(@"\breturnedAt\d*\b");

    private static readonly Regex CommentOrString = new(
        "//[^\\n]*|/\\*.*?\\*/|\"(?:[^\"\\\\\\n]|\\\\.)*\"",
        RegexOptions.Singleline);

    private static IEnumerable<string> CodeFiles()
    {
        string tests = Path.GetFullPath(Path.Combine(TestPaths.Src, "..", "tests"));
        return new[] { TestPaths.Src, tests }
            .Where(Directory.Exists)
            .SelectMany(d => Directory.GetFiles(d, "*.cs", SearchOption.AllDirectories))
            .Where(f => !Regex.IsMatch(f.Replace('\\', '/'), "/(bin|obj|_quality|\\.nuget)/"))
            .Where(f => !f.EndsWith("ReturnNameRulesTests.cs", StringComparison.Ordinal));
    }

    private static string CodeOnly(string text)
    {
        return CommentOrString.Replace(text, m => new string(' ', m.Length));
    }

    [TestCase("int returnedAt12 = 4;", 1)]
    [TestCase("int returnedAt = 4;", 1)]
    [TestCase("return returnedAt3;", 1)]
    [TestCase("int count = 4;", 0)]
    [TestCase("// returnedAt12 is a comment", 0)]
    [TestCase("string s = \"returnedAt12\";", 0)]
    [TestCase("int returnedAtMarker = 1;", 0)]
    [TestCase("int xreturnedAt12 = 1;", 0)]
    public void RowNameDetector_FindsWhatItShould(string code, int expected)
    {
        Assert.That(RowName.Matches(CodeOnly(code)).Count, Is.EqualTo(expected), code);
    }

    [Test]
    public void NoVariableIsNamedAfterTheCodeRow()
    {
        var bad = new List<string>();
        foreach (string file in CodeFiles())
        {
            string[] lines = CodeOnly(File.ReadAllText(file)).Split('\n');
            bad.AddRange(Enumerable.Range(0, lines.Length)
                .Where(i => RowName.IsMatch(lines[i]))
                .Select(i => $"{Path.GetFileName(file)}:{i + 1}"));
        }

        Assert.That(bad, Is.Empty,
            "name the returned value after what it holds, never returnedAt<N> (the row in the code)");
    }
}
