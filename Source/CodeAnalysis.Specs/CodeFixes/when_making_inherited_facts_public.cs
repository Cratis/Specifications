// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Specifications.CodeAnalysis.Specs.Testing;
using Cratis.Specifications.CodeFixes;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Cratis.Specifications.CodeAnalysis.Specs.CodeFixes;

public class when_making_inherited_facts_public
{
    readonly InheritedFactMustNotBePrivateCodeFixProvider _provider = new();

    [Fact]
    public async Task should_make_every_hidden_fact_public()
    {
        var document = CodeFixScenario.Create("""
            public abstract class Shared : Cratis.Specifications.Specification
            {
                // Keep the comment.
                [Xunit.Fact] void should_first() { }
                [Xunit.Fact] private void should_second() { }
                [Xunit.Fact]
                async System.Threading.Tasks.Task should_third() => await System.Threading.Tasks.Task.CompletedTask;
                void Because() { }
            }
            public class Example : Shared { }
            """, [CodeFixScenario.Xunit2]);

        var repaired = await CodeFixScenario.ApplyFixAll(_provider, document, CodeFixScenario.InheritedFactId);

        var methods = (await repaired.GetSyntaxRootAsync()).DescendantNodes().OfType<MethodDeclarationSyntax>().ToDictionary(
            method => method.Identifier.ValueText,
            method => string.Join(' ', method.Modifiers.Select(modifier => modifier.ValueText)));
        Assert.Equal("public", methods["should_first"]);
        Assert.Equal("public", methods["should_second"]);
        Assert.Equal("public async", methods["should_third"]);
        Assert.Equal(string.Empty, methods["Because"]);
        Assert.Contains("// Keep the comment.", (await repaired.GetTextAsync()).ToString());
        await CodeFixScenario.AssertCompiles(repaired);
        Assert.Empty(await CodeFixScenario.Diagnostics(repaired, CodeFixScenario.InheritedFactId));
    }

    [Theory]
    [InlineData("class Hidden { } public abstract class Example : Cratis.Specifications.Specification { [Xunit.Fact] void should_work(Hidden value) { } }")]
    [InlineData("public abstract class Example : Cratis.Specifications.Specification {\n[Xunit.Fact]\n#if DEBUG\nprivate\n#endif\nvoid should_work() { } }")]
    public async Task should_not_offer_a_fix_that_does_not_compile_or_is_ambiguous(string source)
    {
        var document = CodeFixScenario.Create(source, [CodeFixScenario.Xunit2]);
        var diagnostic = Assert.Single(await CodeFixScenario.Diagnostics(document, CodeFixScenario.InheritedFactId));

        Assert.Empty(await CodeFixScenario.Actions(_provider, document, diagnostic));
    }
}
