// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Specifications.CodeAnalysis.Analyzers;
using Cratis.Specifications.CodeAnalysis.Specs.Testing;
using Microsoft.CodeAnalysis;

namespace Cratis.Specifications.CodeAnalysis.Specs.Analyzers.for_InheritedFactMustNotBePrivateAnalyzer.when_analyzing;

public class and_an_abstract_specification_has_no_derived_specification : Specification
{
    const string Usage = """
    public abstract class a_shared_outcome : Cratis.Specifications.Specification
    {
        [Xunit.Fact] void {|#0:should_first|}() { }
    }
    """;

    Task _result;

    void Because() => _result = AnalyzerVerifier<InheritedFactMustNotBePrivateAnalyzer>.VerifyAnalyzerOnCompilingSource(
        SpecSource.Wrap(Usage),
        new ExpectedDiagnostic(DiagnosticIds.InheritedFactMustNotBePrivate, DiagnosticSeverity.Warning, "should_first", "any specification that derives from it"));

    [Fact] Task should_report_the_hidden_fact() => _result;
}
