// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Specifications.CodeAnalysis.Specs.Testing;
using Cratis.Specifications.CodeFixes;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Cratis.Specifications.CodeAnalysis.Specs.CodeFixes;

public class when_fixing_test_methods
{
    readonly ShouldMethodMustBeTestMethodCodeFixProvider _provider = new();

    [Theory]
    [InlineData(CodeFixScenario.Xunit2, "Xunit.Fact", "private")]
    [InlineData(CodeFixScenario.Xunit3, "Xunit.Fact", "private")]
    [InlineData(CodeFixScenario.NUnit, "NUnit.Framework.Test", "public")]
    [InlineData(CodeFixScenario.NUnit5, "NUnit.Framework.Test", "public")]
    [InlineData(CodeFixScenario.TUnit, "TUnit.Core.Test", "private")]
    public async Task should_add_only_the_supported_test_attribute_and_required_accessibility(string framework, string attribute, string accessibility)
    {
        var document = CodeFixScenario.Create("""
            public class Example : Cratis.Specifications.Specification
            {
                // Describe the test.
                [System.Obsolete]
                private /* keep this */ async System.Threading.Tasks.Task should_work()
                {
                    // Keep the body.
                    await System.Threading.Tasks.Task.CompletedTask;
                }
            }
            """, [framework]);
        var diagnostic = Assert.Single(await CodeFixScenario.Diagnostics(document, CodeFixScenario.MethodId));

        var action = Assert.Single(await CodeFixScenario.Actions(_provider, document, diagnostic));
        var repaired = await CodeFixScenario.Apply(action, document);

        var method = Assert.Single((await repaired.GetSyntaxRootAsync()).DescendantNodes().OfType<MethodDeclarationSyntax>());
        Assert.Equal($"global::{attribute}Attribute", method.AttributeLists.First().Attributes.Single().Name.ToString());
        Assert.Equal("System.Obsolete", method.AttributeLists.Last().Attributes.Single().Name.ToString());
        Assert.Equal([accessibility, "async"], method.Modifiers.Select(modifier => modifier.ValueText));
        Assert.Contains("// Describe the test.", method.GetLeadingTrivia().ToFullString());
        Assert.Contains("/* keep this */", method.Modifiers.First().TrailingTrivia.ToFullString());
        Assert.Contains("// Keep the body.", method.Body.ToFullString());
        await CodeFixScenario.AssertCompiles(repaired);
        Assert.Empty(await CodeFixScenario.Diagnostics(repaired, CodeFixScenario.MethodId));
        var repeatedDiagnostic = await CodeFixScenario.DiagnosticAt(repaired, CodeFixScenario.MethodId, "should_work");
        Assert.Empty(await CodeFixScenario.Actions(_provider, repaired, repeatedDiagnostic));
    }

    [Theory]
    [InlineData("public class Example : Cratis.Specifications.Specification { void should_work(int value) { } }")]
    [InlineData("public class Example : Cratis.Specifications.Specification { void should_work<T>() { } }")]
    [InlineData("public abstract class Example : Cratis.Specifications.Specification { public abstract void should_work(); }")]
    [InlineData("public class Example : Cratis.Specifications.Specification { static void should_work() { } }")]
    [InlineData("public partial class Example : Cratis.Specifications.Specification { partial void should_work(); partial void should_work() { } }")]
    [InlineData("public class Example : Cratis.Specifications.Specification { int should_work() => 0; }")]
    [InlineData("public class Example : Cratis.Specifications.Specification { MissingType should_work() => default; }")]
    [InlineData("public class Example : Cratis.Specifications.Specification { [MissingAttribute] void should_work() { } }")]
    [InlineData("public class Example : Cratis.Specifications.Specification { async void should_work() => await System.Threading.Tasks.Task.CompletedTask; }")]
    [InlineData("public class Example : Cratis.Specifications.Specification { ref System.Threading.Tasks.Task should_work() => throw null!; }")]
    [InlineData("public class Example : Cratis.Specifications.Specification { [Xunit.Fact] void should_work() { } }")]
    [InlineData("public class Outer { public class Example : Cratis.Specifications.Specification { void should_work() { } } }")]
    [InlineData("file class Example : Cratis.Specifications.Specification { void should_work() { } }")]
    [InlineData("public partial class Example : Cratis.Specifications.Specification { void should_work() { } } public partial class Example { }")]
    [InlineData("internal class Example : Cratis.Specifications.Specification { void should_work() { } }")]
    public async Task should_not_offer_unsafe_method_repairs(string source)
    {
        var document = CodeFixScenario.Create(source, [CodeFixScenario.Xunit2]);
        var diagnostic = await CodeFixScenario.DiagnosticAt(document, CodeFixScenario.MethodId, "should_work");

        var actions = await CodeFixScenario.Actions(_provider, document, diagnostic);

        Assert.Empty(actions);
    }

    [Fact]
    public async Task should_not_promote_a_protected_virtual_method_that_a_derived_specification_overrides()
    {
        var document = CodeFixScenario.Create("""
            public class Base : Cratis.Specifications.Specification
            {
                protected virtual void should_work() { }
            }

            public class Derived : Base
            {
                protected override void should_work() { }
            }
            """, [CodeFixScenario.NUnit]);
        var diagnostic = await CodeFixScenario.DiagnosticAt(document, CodeFixScenario.MethodId, "should_work");

        var actions = await CodeFixScenario.Actions(_provider, document, diagnostic);

        Assert.Empty(actions);
    }

    [Theory]
    [InlineData(CodeFixScenario.Xunit2, false)]
    [InlineData(CodeFixScenario.Xunit2, true)]
    [InlineData(CodeFixScenario.NUnit, false)]
    [InlineData(CodeFixScenario.NUnit, true)]
    public async Task should_not_offer_a_repair_when_conditional_directives_sit_among_the_method_modifiers(string framework, bool debug)
    {
        var document = CodeFixScenario.Create("public class Example : Cratis.Specifications.Specification\n{\n#if DEBUG\n    private\n#endif\n    void should_work() { }\n}",
            [framework], preprocessorSymbols: debug ? ["DEBUG"] : []);
        var diagnostic = await CodeFixScenario.DiagnosticAt(document, CodeFixScenario.MethodId, "should_work");

        var actions = await CodeFixScenario.Actions(_provider, document, diagnostic);

        Assert.Empty(actions);
    }

    [Fact]
    public async Task should_fix_only_independently_eligible_methods_in_fix_all()
    {
        var document = CodeFixScenario.Create("""
            public class Example : Cratis.Specifications.Specification
            {
                void should_work() { }
                void should_also_work() { }
                void should_keep_its_parameter(int value) { }
            }
            """, [CodeFixScenario.Xunit2]);
        var repaired = await CodeFixScenario.ApplyFixAll(_provider, document, CodeFixScenario.MethodId);

        await CodeFixScenario.AssertCompiles(repaired);
        var remaining = Assert.Single(await CodeFixScenario.Diagnostics(repaired, CodeFixScenario.MethodId));
        var source = await repaired.GetTextAsync();
        Assert.Equal("should_keep_its_parameter", source.ToString(remaining.Location.SourceSpan));
    }
}
