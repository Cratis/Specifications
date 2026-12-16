// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Specifications.CodeAnalysis.Specs.Testing;
using Cratis.Specifications.CodeFixes;

namespace Cratis.Specifications.CodeAnalysis.Specs.CodeFixes;

public class when_framework_or_document_is_not_supported
{
    [Theory]
    [InlineData("missing")]
    [InlineData("mixed")]
    [InlineData("ambiguous")]
    [InlineData("lookalike")]
    [InlineData("shadowed")]
    [InlineData("native")]
    [InlineData("generated")]
    public async Task should_not_offer_either_fix(string scenario)
    {
        var frameworks = scenario switch
        {
            "missing" or "lookalike" => [],
            "mixed" => new[] { CodeFixScenario.Xunit2, CodeFixScenario.NUnit },
            "ambiguous" => [CodeFixScenario.Xunit2, CodeFixScenario.Xunit3],
            _ => [CodeFixScenario.Xunit2]
        };
        var lookalike = scenario is "lookalike" or "shadowed" ? "namespace Xunit { public class FactAttribute : System.Attribute { } }" : "";
        var fileName = scenario == "generated" ? "Generated.g.cs" : "Test.cs";
        var document = CodeFixScenario.Create($$"""
            public class Given : Cratis.Specifications.Specification { }
            public class Example : Given { void should_work() { } }
            internal class Hidden : Given { [Xunit.Fact] void should_already_run() { } }
            {{lookalike}}
            """, frameworks, scenario == "native", fileName);
        var method = await CodeFixScenario.DiagnosticAt(document, CodeFixScenario.MethodId, "should_work");
        var type = await CodeFixScenario.DiagnosticAt(document, CodeFixScenario.TypeId, "Hidden");

        var methodActions = await CodeFixScenario.Actions(new ShouldMethodMustBeTestMethodCodeFixProvider(), document, method);
        var typeActions = await CodeFixScenario.Actions(new SpecificationMustBePublicCodeFixProvider(), document, type);

        Assert.Empty(methodActions);
        Assert.Empty(typeActions);
    }
}
