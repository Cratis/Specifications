// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Specifications.CodeAnalysis.Analyzers;
using Cratis.Specifications.CodeAnalysis.Specs.Testing;
using Microsoft.CodeAnalysis;

namespace Cratis.Specifications.CodeAnalysis.Specs.Analyzers.for_InheritedFactMustNotBePrivateAnalyzer.when_analyzing;

public class and_the_base_is_generic_and_two_levels_up : Specification
{
    const string Usage = """
    public abstract class a_shared_outcome<T> : Cratis.Specifications.Specification
    {
        [Xunit.Fact] void {|#0:should_first|}() { }
    }
    public abstract class a_number_outcome : a_shared_outcome<int> { }
    public class when_deriving : a_number_outcome { }
    """;

    Task _result;

    void Because() => _result = AnalyzerVerifier<InheritedFactMustNotBePrivateAnalyzer>.VerifyAnalyzerOnCompilingSource(
        SpecSource.Wrap(Usage),
        new ExpectedDiagnostic(DiagnosticIds.InheritedFactMustNotBePrivate, DiagnosticSeverity.Warning, "should_first", "'when_deriving'"));

    [Fact] Task should_report_the_hidden_fact() => _result;
}
