// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Specifications.CodeAnalysis.Analyzers;
using Cratis.Specifications.CodeAnalysis.Specs.Testing;
using Microsoft.CodeAnalysis;

namespace Cratis.Specifications.CodeAnalysis.Specs.Analyzers.for_InheritedFactMustNotBePrivateAnalyzer.when_analyzing;

public class and_a_derived_specification_has_only_inherited_private_facts : Specification
{
    const string Usage = """
    public abstract class a_shared_outcome : Cratis.Specifications.Specification
    {
        [Xunit.Fact] void {|#0:should_first|}() { }
        [Xunit.Theory] private void {|#1:should_second|}() { }
    }
    public class when_deriving : a_shared_outcome { }
    """;

    Task _result;

    void Because() => _result = AnalyzerVerifier<InheritedFactMustNotBePrivateAnalyzer>.VerifyAnalyzerOnCompilingSource(
        SpecSource.Wrap(Usage),
        new ExpectedDiagnostic(DiagnosticIds.InheritedFactMustNotBePrivate, DiagnosticSeverity.Warning, "should_first", "a_shared_outcome", "'when_deriving'"),
        new ExpectedDiagnostic(DiagnosticIds.InheritedFactMustNotBePrivate, DiagnosticSeverity.Warning, "should_second", "'when_deriving'"));

    [Fact] Task should_report_the_hidden_facts() => _result;
}
