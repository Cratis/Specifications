// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Specifications.CodeAnalysis;

/// <summary>
/// Diagnostic IDs for the Cratis Specifications analyzers.
/// </summary>
public static class DiagnosticIds
{
    /// <summary>
    /// A test method (e.g. [Fact]/[Test]) inside a Specification-derived class must be named 'should_*'.
    /// </summary>
    public const string FactMethodMustBeNamedShould = "CRSPEC0001";

    /// <summary>
    /// A file must declare at most one Specification-derived class.
    /// </summary>
    public const string OneSpecificationPerFile = "CRSPEC0002";

    /// <summary>
    /// A test method must not be declared on a Specification context type in a 'given' namespace.
    /// </summary>
    public const string FactOnGivenBaseClass = "CRSPEC0003";

    /// <summary>
    /// A 'should_*' method inside a Specification must carry a test attribute, otherwise it never runs.
    /// </summary>
    public const string ShouldMethodMustBeTestMethod = "CRSPEC0004";

    /// <summary>
    /// A lifecycle method (Establish/Because/Destroy) must not call its base implementation explicitly.
    /// </summary>
    public const string DoNotCallBaseLifecycleMethod = "CRSPEC0005";

    /// <summary>
    /// A Specification that declares test methods must be public so the runner discovers it.
    /// </summary>
    public const string SpecificationMustBePublic = "CRSPEC0006";

    /// <summary>
    /// The action under test (Because) must not be declared on a reusable 'given' context.
    /// </summary>
    public const string BecauseMustNotBeOnGivenContext = "CRSPEC0007";

    /// <summary>
    /// A fact (test method) must not modify the shared specification context, since facts share state and must not depend on execution order.
    /// </summary>
    public const string FactMustNotModifySharedContext = "CRSPEC0008";

    /// <summary>
    /// A specification declares both lifecycle names for one phase.
    /// </summary>
    public const string AmbiguousLifecycleAliases = "CRSPEC0009";

    /// <summary>
    /// A fact calls a member on the shared specification context that, by its name, changes it (an action, a consuming read or a nested collection change).
    /// </summary>
    /// <remarks>
    /// <c>CRSPEC0010</c> and <c>CRSPEC0011</c> belong to the native runner's source generator.
    /// </remarks>
    public const string FactShouldNotCallStateChangingMembersOnSharedContext = "CRSPEC0012";

    /// <summary>
    /// A private xUnit test method on a specification others derive from is never run for the derived specifications.
    /// </summary>
    public const string InheritedFactMustNotBePrivate = "CRSPEC0013";
}
