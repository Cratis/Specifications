// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Specifications.CodeAnalysis.Analyzers;
using Cratis.Specifications.CodeAnalysis.Specs.Testing;
using Microsoft.CodeAnalysis;

namespace Cratis.Specifications.CodeAnalysis.Specs.Analyzers.for_InheritedFactMustNotBePrivateAnalyzer.when_analyzing;

public class and_a_derived_specification_has_facts_of_its_own : Specification
{
    const string Usage = """
    public class when_doing : Cratis.Specifications.Specification
    {
        [Xunit.Fact] void {|#0:should_first|}() { }
    }
    public class when_doing_more : when_doing
    {
        [Xunit.Fact] void should_second() { }
    }
    """;

    Task _result;

    void Because() => _result = AnalyzerVerifier<InheritedFactMustNotBePrivateAnalyzer>.VerifyAnalyzerOnCompilingSource(
        SpecSource.Wrap(Usage),
        new ExpectedDiagnostic(DiagnosticIds.InheritedFactMustNotBePrivate, DiagnosticSeverity.Warning, "should_first", "'when_doing_more'"));

    [Fact] Task should_report_the_hidden_fact() => _result;
}
