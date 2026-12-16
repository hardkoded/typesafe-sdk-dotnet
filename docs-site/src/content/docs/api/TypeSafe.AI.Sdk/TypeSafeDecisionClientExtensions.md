---
title: "TypeSafeDecisionClientExtensions"
description: "IDecisionClient helpers for ITypeSafeClient."
editUrl: false
prev: false
next: false
sidebar:
  label: "TypeSafeDecisionClientExtensions"
  hidden: true
---

<a id="TypeSafe_AI_Sdk_TypeSafeDecisionClientExtensions"></a>

Namespace: [TypeSafe.AI.Sdk](/api/TypeSafe.AI.Sdk/)


```csharp
[Experimental("MEAI001", UrlFormat = "https://aka.ms/dotnet/diagnostics/{0}")]
public static class TypeSafeDecisionClientExtensions
```


`IDecisionClient` helpers for [ITypeSafeClient](/api/TypeSafe.AI.Sdk/ITypeSafeClient/).

**Inheritance:** [object](https://learn.microsoft.com/dotnet/api/system.object)

[View source](https://github.com/hardkoded/typesafe-sdk-dotnet/blob/main/src/TypeSafe.AI.Sdk.Microsoft.Extensions.AI/TypeSafeDecisionClientExtensions.cs#L13)

## Methods

<a id="TypeSafe_AI_Sdk_TypeSafeDecisionClientExtensions_AsIDecisionClient_"></a>
<a id="TypeSafe_AI_Sdk_TypeSafeDecisionClientExtensions_AsIDecisionClient_TypeSafe_AI_Sdk_ITypeSafeClient_"></a>

### AsIDecisionClient(ITypeSafeClient)


```csharp
[Experimental("MEAI001", UrlFormat = "https://aka.ms/dotnet/diagnostics/{0}")]
public static TypeSafeDecisionClient AsIDecisionClient(this ITypeSafeClient client)
```


Use &lt;code class="paramref"&gt;client&lt;/code&gt; as an `IDecisionClient`.
The returned client does not dispose &lt;code class="paramref"&gt;client&lt;/code&gt;.

**Parameters**

| Name | Type | Description |
| --- | --- | --- |
| `client` | [ITypeSafeClient](/api/TypeSafe.AI.Sdk/ITypeSafeClient/) | The TypeSafe client that performs System One requests. |

**Returns:** [TypeSafeDecisionClient](/api/TypeSafe.AI.Sdk/TypeSafeDecisionClient/)

**Exceptions**

| Type | Condition |
| --- | --- |
| [ArgumentNullException](https://learn.microsoft.com/dotnet/api/system.argumentnullexception) | &lt;code class="paramref"&gt;client&lt;/code&gt; is `null`. |

[View source](https://github.com/hardkoded/typesafe-sdk-dotnet/blob/main/src/TypeSafe.AI.Sdk.Microsoft.Extensions.AI/TypeSafeDecisionClientExtensions.cs#L24)
