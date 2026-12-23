// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Specifications.CodeAnalysis.Analyzers;
using Cratis.Specifications.CodeAnalysis.Specs.Testing;

namespace Cratis.Specifications.CodeAnalysis.Specs.Analyzers.for_InheritedFactMustNotBePrivateAnalyzer.when_analyzing;

public class and_the_attribute_is_not_from_xunit : Specification
{
    const string Usage = """
    public sealed class FactAttribute : Attribute { }
    public abstract class a_shared_outcome : Cratis.Specifications.Specification
    {
        [Fact] void should_run_in_the_native_runner() { }
        [NUnit.Framework.Test] void should_run_in_nunit() { }
        [TUnit.Core.Test] void should_run_in_tunit() { }
    }
    public class when_deriving : a_shared_outcome { }
    """;

    Task _result;

    void Because() => _result = AnalyzerVerifier<InheritedFactMustNotBePrivateAnalyzer>.VerifyAnalyzerOnCompilingSource(SpecSource.Wrap(Usage));

    [Fact] Task should_not_report_any_diagnostics() => _result;
}
