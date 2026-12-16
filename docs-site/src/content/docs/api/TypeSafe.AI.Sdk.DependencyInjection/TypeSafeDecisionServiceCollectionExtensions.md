---
title: "TypeSafeDecisionServiceCollectionExtensions"
description: "Dependency-injection helpers for TypeSafeDecisionClient."
editUrl: false
prev: false
next: false
sidebar:
  label: "TypeSafeDecisionServiceCollectionExtensions"
  hidden: true
---

<a id="TypeSafe_AI_Sdk_DependencyInjection_TypeSafeDecisionServiceCollectionExtensions"></a>

Namespace: [TypeSafe.AI.Sdk.DependencyInjection](/api/TypeSafe.AI.Sdk.DependencyInjection/)


```csharp
[Experimental("MEAI001", UrlFormat = "https://aka.ms/dotnet/diagnostics/{0}")]
public static class TypeSafeDecisionServiceCollectionExtensions
```


Dependency-injection helpers for [TypeSafeDecisionClient](/api/TypeSafe.AI.Sdk/TypeSafeDecisionClient/).

**Inheritance:** [object](https://learn.microsoft.com/dotnet/api/system.object)

[View source](https://github.com/hardkoded/typesafe-sdk-dotnet/blob/main/src/TypeSafe.AI.Sdk.Microsoft.Extensions.AI/DependencyInjection/TypeSafeDecisionServiceCollectionExtensions.cs#L14)

## Methods

<a id="TypeSafe_AI_Sdk_DependencyInjection_TypeSafeDecisionServiceCollectionExtensions_AddTypeSafeDecisionClient_"></a>
<a id="TypeSafe_AI_Sdk_DependencyInjection_TypeSafeDecisionServiceCollectionExtensions_AddTypeSafeDecisionClient_Microsoft_Extensions_DependencyInjection_IServiceCollection_System_Action_TypeSafe_AI_Sdk_TypeSafeClientOptions__"></a>

### `AddTypeSafeDecisionClient(IServiceCollection, Action<TypeSafeClientOptions>?)`


```csharp
[Experimental("MEAI001", UrlFormat = "https://aka.ms/dotnet/diagnostics/{0}")]
public static IServiceCollection AddTypeSafeDecisionClient(this IServiceCollection services, Action<TypeSafeClientOptions>? configure = null)
```


Register [ITypeSafeClient](/api/TypeSafe.AI.Sdk/ITypeSafeClient/) and a singleton `IDecisionClient` that calls it.
The decision client does not dispose the TypeSafe client.

**Parameters**

| Name | Type | Description |
| --- | --- | --- |
| `services` | [IServiceCollection](https://learn.microsoft.com/dotnet/api/microsoft.extensions.dependencyinjection.iservicecollection) | The service collection. |
| `configure` | [Action&lt;TypeSafeClientOptions&gt;](https://learn.microsoft.com/dotnet/api/system.action-1) | Optional TypeSafe client configuration. |

**Returns:** [IServiceCollection](https://learn.microsoft.com/dotnet/api/microsoft.extensions.dependencyinjection.iservicecollection) — The same service collection, so calls can be chained.

For logging or other decision middleware, reference `Microsoft.Extensions.AI` and call
`AddDecisionClient` with [AsIDecisionClient(ITypeSafeClient)](/api/TypeSafe.AI.Sdk/TypeSafeDecisionClientExtensions/#TypeSafe_AI_Sdk_TypeSafeDecisionClientExtensions_AsIDecisionClient_TypeSafe_AI_Sdk_ITypeSafeClient_)
instead of this method. Registering both replaces one of the `IDecisionClient` entries.

[View source](https://github.com/hardkoded/typesafe-sdk-dotnet/blob/main/src/TypeSafe.AI.Sdk.Microsoft.Extensions.AI/DependencyInjection/TypeSafeDecisionServiceCollectionExtensions.cs#L31)
