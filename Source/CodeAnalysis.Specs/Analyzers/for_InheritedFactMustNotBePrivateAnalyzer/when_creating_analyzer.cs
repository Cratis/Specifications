// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Specifications.CodeAnalysis.Analyzers;

namespace Cratis.Specifications.CodeAnalysis.Specs.Analyzers.for_InheritedFactMustNotBePrivateAnalyzer;

public class when_creating_analyzer : Specification
{
    InheritedFactMustNotBePrivateAnalyzer _analyzer;

    void Establish() => _analyzer = new InheritedFactMustNotBePrivateAnalyzer();

    [Fact] void should_support_only_crspec0013() => _analyzer.SupportedDiagnostics.Select(d => d.Id).ShouldContainOnly(DiagnosticIds.InheritedFactMustNotBePrivate);
}
