// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Specifications.CodeAnalysis.Specs.Testing;
using Cratis.Specifications.CodeFixes;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Cratis.Specifications.CodeAnalysis.Specs.CodeFixes;

public class when_making_specifications_public
{
    readonly SpecificationMustBePublicCodeFixProvider _provider = new();

    [Theory]
    [InlineData("")]
    [InlineData("internal ")]
    public async Task should_make_only_the_specification_public_with_a_public_base_chain(string accessibility)
    {
        var document = CodeFixScenario.Create($$"""
            public class Outer<T> { public class Argument { } }
            public class Given<T> : Cratis.Specifications.Specification { }
            // Keep the specification comment.
            {{accessibility}}sealed class Example : Given<Outer<int>.Argument>
            {
                [Xunit.Fact] public void should_work() { }
            }
            """, [CodeFixScenario.Xunit2]);
        var diagnostic = Assert.Single(await CodeFixScenario.Diagnostics(document, CodeFixScenario.TypeId));

        var action = Assert.Single(await CodeFixScenario.Actions(_provider, document, diagnostic));
        var repaired = await CodeFixScenario.Apply(action, document);

        var before = (await document.GetSyntaxRootAsync()).DescendantNodes().OfType<ClassDeclarationSyntax>().ToArray();
        var after = (await repaired.GetSyntaxRootAsync()).DescendantNodes().OfType<ClassDeclarationSyntax>().ToArray();
        var specification = after.Single(node => node.Identifier.ValueText == "Example");
        Assert.Equal(["public", "sealed"], specification.Modifiers.Select(modifier => modifier.ValueText));
        Assert.Contains("// Keep the specification comment.", specification.GetLeadingTrivia().ToFullString());
        Assert.Equal(before.Where(node => node.Identifier.ValueText != "Example").Select(node => node.ToFullString()),
            after.Where(node => node.Identifier.ValueText != "Example").Select(node => node.ToFullString()));
        await CodeFixScenario.AssertCompiles(repaired);
        Assert.Empty(await CodeFixScenario.Diagnostics(repaired, CodeFixScenario.TypeId));
        var repeatedDiagnostic = await CodeFixScenario.DiagnosticAt(repaired, CodeFixScenario.TypeId, "Example");
        Assert.Empty(await CodeFixScenario.Actions(_provider, repaired, repeatedDiagnostic));
    }

    [Theory]
    [InlineData("#if DEBUG\ninternal\n#endif\nsealed class Example : Cratis.Specifications.Specification { [Xunit.Fact] public void should_work() { } }", true)]
    [InlineData("#if DEBUG\ninternal\n#endif\nsealed class Example : Cratis.Specifications.Specification { [Xunit.Fact] public void should_work() { } }", false)]
    [InlineData("[System.Serializable]\n#if DEBUG\ninternal\n#endif\nclass Example : Cratis.Specifications.Specification { [Xunit.Fact] public void should_work() { } }", true)]
    [InlineData("[System.Serializable]\n#if DEBUG\ninternal\n#endif\nclass Example : Cratis.Specifications.Specification { [Xunit.Fact] public void should_work() { } }", false)]
    public async Task should_not_offer_a_fix_when_conditional_directives_sit_among_the_modifiers(string source, bool debug)
    {
        var document = CodeFixScenario.Create(source, [CodeFixScenario.Xunit2], preprocessorSymbols: debug ? ["DEBUG"] : []);
        var diagnostic = await CodeFixScenario.DiagnosticAt(document, CodeFixScenario.TypeId, "Example");

        var actions = await CodeFixScenario.Actions(_provider, document, diagnostic);

        Assert.Empty(actions);
    }

    [Fact]
    public async Task should_make_a_specification_public_when_a_conditional_block_wraps_the_whole_declaration()
    {
        var document = CodeFixScenario.Create("#if DEBUG\ninternal sealed class Example : Cratis.Specifications.Specification\n{\n    [Xunit.Fact] public void should_work() { }\n}\n#endif",
            [CodeFixScenario.Xunit2], preprocessorSymbols: ["DEBUG"]);
        var diagnostic = await CodeFixScenario.DiagnosticAt(document, CodeFixScenario.TypeId, "Example");

        var action = Assert.Single(await CodeFixScenario.Actions(_provider, document, diagnostic));
        var repaired = await CodeFixScenario.Apply(action, document);

        var specification = (await repaired.GetSyntaxRootAsync()).DescendantNodes().OfType<ClassDeclarationSyntax>().Single(node => node.Identifier.ValueText == "Example");
        Assert.Equal(["public", "sealed"], specification.Modifiers.Select(modifier => modifier.ValueText));
        Assert.StartsWith("#if DEBUG", (await repaired.GetTextAsync()).ToString());
        await CodeFixScenario.AssertCompiles(repaired);
    }

    [Theory]
    [InlineData("class Given : Cratis.Specifications.Specification { } class Example : Given { [Xunit.Fact] void should_work() { } }")]
    [InlineData("class Outer<T> { public class Argument { } } public class Given<T> : Cratis.Specifications.Specification { } class Example : Given<Outer<int>.Argument> { [Xunit.Fact] void should_work() { } }")]
    [InlineData("class Argument { } public class Given<T> : Cratis.Specifications.Specification { } class Example : Given<Argument[]> { [Xunit.Fact] void should_work() { } }")]
    [InlineData("interface Hidden { } class Example<T> : Cratis.Specifications.Specification where T : Hidden { [Xunit.Fact] void should_work() { } }")]
    [InlineData("file class Example : Cratis.Specifications.Specification { [Xunit.Fact] void should_work() { } }")]
    [InlineData("class Outer { public class Example : Cratis.Specifications.Specification { [Xunit.Fact] void should_work() { } } }")]
    [InlineData("partial class Example : Cratis.Specifications.Specification { [Xunit.Fact] void should_work() { } } partial class Example { }")]
    [InlineData("class Example : Cratis.Specifications.Specification { [Other.Fact] void should_work() { } } namespace Other { public class FactAttribute : System.Attribute { } }")]
    public async Task should_not_offer_accessibility_cascades_or_unrecognized_tests(string source)
    {
        var document = CodeFixScenario.Create(source, [CodeFixScenario.Xunit2]);
        var diagnostic = await CodeFixScenario.DiagnosticAt(document, CodeFixScenario.TypeId, "Example");

        var actions = await CodeFixScenario.Actions(_provider, document, diagnostic);

        Assert.Empty(actions);
    }

    [Fact]
    public async Task should_not_promote_a_derived_specification_when_its_base_is_only_eligible_in_the_same_batch()
    {
        var document = CodeFixScenario.Create("""
            class Given : Cratis.Specifications.Specification { [Xunit.Fact] void should_work() { } }
            class Example : Given { [Xunit.Fact] void should_also_work() { } }
            class Independent : Cratis.Specifications.Specification { [Xunit.Fact] void should_run() { } }
            """, [CodeFixScenario.Xunit2]);

        var repaired = await CodeFixScenario.ApplyFixAll(_provider, document, CodeFixScenario.TypeId);

        await CodeFixScenario.AssertCompiles(repaired);
        var remaining = Assert.Single(await CodeFixScenario.Diagnostics(repaired, CodeFixScenario.TypeId));
        Assert.Equal("Example", (await repaired.GetTextAsync()).ToString(remaining.Location.SourceSpan));
    }
}
