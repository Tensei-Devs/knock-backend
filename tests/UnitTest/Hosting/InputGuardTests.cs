using AwesomeAssertions;
using Knock.Hosting.Http;
using Xunit;

namespace Knock.UnitTest.Hosting;

/// <summary>KNOCK-266: revisión común de entradas (caracteres de control, direccionales, sustitutos sueltos, claves con <c>$</c> o punto, topes de profundidad y de elementos).</summary>
public class InputGuardTests
{
    private const string _unique = "valor-unico-9f3a7c1e-no-debe-aparecer";

    private sealed record Child(string? Name);

    private sealed record Parent(string? Title, Child? Child, IReadOnlyList<string>? Items, Dictionary<string, string>? Extra);

    private sealed class Node(Node? next)
    {
        public Node? Next { get; } = next;
    }

    [Theory]
    [InlineData("Ana")]
    [InlineData("Pérez-Núñez O'Brien")]
    [InlineData("línea uno\nlínea dos\ttab\r")]
    [InlineData("\U0001F600 \U0001F468‍\U0001F469‍\U0001F467 ❤️")]
    [InlineData("<script>alert(1)</script>")]
    [InlineData("{\"$ne\":null}")]
    [InlineData("../../etc/passwd")]
    [InlineData("'; DROP TABLE x;--")]
    public void IsSafeText_AcceptsOrdinaryTextEmojisAndInertAttackStrings(string value) =>
        InputGuard.IsSafeText(value).Should().BeTrue();

    [Theory]
    [InlineData("a\0b")]
    [InlineData("\0")]
    [InlineData("a\u001Bb")]
    [InlineData("a\u007Fb")]
    [InlineData("a\u0085b")]
    [InlineData("a‮b")]
    [InlineData("a⁦b")]
    [InlineData("﻿a")]
    public void IsSafeText_RejectsControlAndBidiCharacters(string value) =>
        InputGuard.IsSafeText(value).Should().BeFalse();

    [Fact]
    public void IsSafeText_RejectsLoneSurrogates()
    {
        InputGuard.IsSafeText(new string(['a', '\uD83D', 'b'])).Should().BeFalse();
        InputGuard.IsSafeText(new string(['a', '\uDE00', 'b'])).Should().BeFalse();
        InputGuard.IsSafeText(new string(['a', '\uD83D'])).Should().BeFalse();
    }

    [Theory]
    [InlineData("$ne", false)]
    [InlineData("$where", false)]
    [InlineData("a.b", false)]
    [InlineData("a\0", false)]
    [InlineData("nombre", true)]
    [InlineData("a$b", true)]
    public void IsSafeKey_RejectsOperatorsAndPaths(string key, bool expected) =>
        InputGuard.IsSafeKey(key).Should().Be(expected);

    [Fact]
    public void Inspect_ReportsTheFieldPathAndNeverTheValue()
    {
        var body = new Parent("ok", new Child(_unique + "\0"), ["bien", _unique + "\u001B"], null);

        var problems = InputGuard.Inspect("body", body);

        problems.Should().BeEquivalentTo("body.child.name", "body.items");
        problems.Should().OnlyContain(path => !path.Contains(_unique, StringComparison.Ordinal));
    }

    [Fact]
    public void Inspect_RejectsDictionaryKeysThatAreMongoOperatorsOrPaths()
    {
        InputGuard.Inspect("b", new Parent("x", null, null, new Dictionary<string, string> { ["$ne"] = "1" })).Should().Equal("b.extra");
        InputGuard.Inspect("b", new Parent("x", null, null, new Dictionary<string, string> { ["a.b"] = "1" })).Should().Equal("b.extra");
        InputGuard.Inspect("b", new Parent("x", null, null, new Dictionary<string, string> { ["nombre"] = "1" })).Should().BeEmpty();
    }

    [Fact]
    public void Inspect_RejectsControlCharactersInDictionaryValues() =>
        InputGuard.Inspect("b", new Parent("x", null, null, new Dictionary<string, string> { ["nombre"] = "a\0" })).Should().Equal("b.extra.nombre");

    [Fact]
    public void Inspect_ChecksPlainStringArguments_ForRouteQueryAndHeaders() =>
        InputGuard.Inspect("id", "65a1b2c3d4e5f60718293a4b\0").Should().Equal("id");

    [Fact]
    public void Inspect_AcceptsNullsAndPrimitives()
    {
        InputGuard.Inspect("x", null).Should().BeEmpty();
        InputGuard.Inspect("x", 5).Should().BeEmpty();
        InputGuard.Inspect("x", new Parent(null, null, null, null)).Should().BeEmpty();
    }

    [Fact]
    public void Inspect_Allows1000ItemsAndRejects1001()
    {
        InputGuard.Inspect("b", new Parent("x", null, [.. Enumerable.Repeat("a", InputGuard.MaxItems)], null)).Should().BeEmpty();
        InputGuard.Inspect("b", new Parent("x", null, [.. Enumerable.Repeat("a", InputGuard.MaxItems + 1)], null)).Should().Equal("b.items");
    }

    [Fact]
    public void Inspect_RejectsNestingBeyondTheMaximumDepth()
    {
        Node? node = null;
        for (var i = 0; i < InputGuard.MaxDepth + 2; i++)
        {
            node = new Node(node);
        }

        InputGuard.Inspect("b", node).Should().NotBeEmpty();
    }
}
