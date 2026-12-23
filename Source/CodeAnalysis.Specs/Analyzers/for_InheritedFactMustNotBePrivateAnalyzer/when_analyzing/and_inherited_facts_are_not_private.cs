// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Specifications.CodeAnalysis.Analyzers;
using Cratis.Specifications.CodeAnalysis.Specs.Testing;

namespace Cratis.Specifications.CodeAnalysis.Specs.Analyzers.for_InheritedFactMustNotBePrivateAnalyzer.when_analyzing;

public class and_inherited_facts_are_not_private : Specification
{
    const string Usage = """
    public abstract class a_shared_outcome : Cratis.Specifications.Specification
    {
        [Xunit.Fact] public void should_first() { }
        [Xunit.Fact] protected void should_second() { }
        [Xunit.Fact] internal void should_third() { }
    }
    public class when_deriving : a_shared_outcome { }
    """;

    Task _result;

    void Because() => _result = AnalyzerVerifier<InheritedFactMustNotBePrivateAnalyzer>.VerifyAnalyzerOnCompilingSource(SpecSource.Wrap(Usage));

    [Fact] Task should_not_report_any_diagnostics() => _result;
}
