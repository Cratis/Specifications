// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Specifications.CodeAnalysis.Analyzers;
using Cratis.Specifications.CodeAnalysis.Specs.Testing;

namespace Cratis.Specifications.CodeAnalysis.Specs.Analyzers.for_InheritedFactMustNotBePrivateAnalyzer.when_analyzing;

public class and_the_fact_is_on_a_given_context : Specification
{
    const string Usage = """
    public abstract class a_context : Cratis.Specifications.Specification
    {
        [Xunit.Fact] void should_first() { }
    }
    public class when_deriving : a_context { }
    """;

    Task _result;

    void Because() => _result = AnalyzerVerifier<InheritedFactMustNotBePrivateAnalyzer>.VerifyAnalyzerOnCompilingSource(SpecSource.Wrap(Usage, "Sample.given"));

    [Fact] Task should_not_report_any_diagnostics() => _result;
}
