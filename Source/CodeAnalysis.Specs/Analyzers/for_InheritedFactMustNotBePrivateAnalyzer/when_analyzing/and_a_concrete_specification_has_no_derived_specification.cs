// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Specifications.CodeAnalysis.Analyzers;
using Cratis.Specifications.CodeAnalysis.Specs.Testing;

namespace Cratis.Specifications.CodeAnalysis.Specs.Analyzers.for_InheritedFactMustNotBePrivateAnalyzer.when_analyzing;

public class and_a_concrete_specification_has_no_derived_specification : Specification
{
    const string Usage = """
    public class when_doing : Cratis.Specifications.Specification
    {
        [Xunit.Fact] void should_first() { }
    }
    """;

    Task _result;

    void Because() => _result = AnalyzerVerifier<InheritedFactMustNotBePrivateAnalyzer>.VerifyAnalyzerOnCompilingSource(SpecSource.Wrap(Usage));

    [Fact] Task should_not_report_any_diagnostics() => _result;
}
