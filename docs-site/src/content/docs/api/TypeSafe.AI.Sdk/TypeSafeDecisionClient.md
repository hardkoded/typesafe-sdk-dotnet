---
title: "TypeSafeDecisionClient"
description: "IDecisionClient for the TypeSafe System One API."
editUrl: false
prev: false
next: false
sidebar:
  label: "TypeSafeDecisionClient"
  hidden: true
---

<a id="TypeSafe_AI_Sdk_TypeSafeDecisionClient"></a>

Namespace: [TypeSafe.AI.Sdk](/api/TypeSafe.AI.Sdk/)


```csharp
[Experimental("MEAI001", UrlFormat = "https://aka.ms/dotnet/diagnostics/{0}")]
public sealed class TypeSafeDecisionClient : IDecisionClient, IDisposable
```


`IDecisionClient` for the TypeSafe System One API.

**Inheritance:** [object](https://learn.microsoft.com/dotnet/api/system.object)

**Implements:** `IDecisionClient`, [IDisposable](https://learn.microsoft.com/dotnet/api/system.idisposable)

Binary questions map to Noul, choice questions to Choice, and score questions to Score.
One System One call answers the whole batch. Typed `DecisionDefinition<T>` calls work
through the extensions in the `Microsoft.Extensions.AI` package, which is separate from this one.
PNG and JPEG `DataContent` (and an [Image](/api/TypeSafe.AI.Sdk/Image/) passed as
`RawRepresentation`) are sent as TypeSafe images. The client adds
`TypeSafe-Danger-Zone-Images: true` on those calls. Other media, including audio, throws
[NotSupportedException](https://learn.microsoft.com/dotnet/api/system.notsupportedexception). Text contents are the state when the request has no state.
Text contents combined with `State` also throw, because System One
has a single state value.
A question missing from the response becomes `UnansweredDecisionAnswer` with no
reason. System One does not report refusals. Transport and HTTP failures throw the usual
[TypeSafeException](/api/TypeSafe.AI.Sdk/TypeSafeException/) types. Choice and score confidence, when the API reports it,
is `AdditionalProperties` under [ConfidencePropertyName](#TypeSafe_AI_Sdk_TypeSafeDecisionClient_ConfidencePropertyName).

[View source](https://github.com/hardkoded/typesafe-sdk-dotnet/blob/main/src/TypeSafe.AI.Sdk.Microsoft.Extensions.AI/TypeSafeDecisionClient.cs#L30)

## Constructors

<a id="TypeSafe_AI_Sdk_TypeSafeDecisionClient__ctor_"></a>
<a id="TypeSafe_AI_Sdk_TypeSafeDecisionClient__ctor_TypeSafe_AI_Sdk_ITypeSafeClient_System_Boolean_"></a>

### TypeSafeDecisionClient(ITypeSafeClient, bool)


```csharp
public TypeSafeDecisionClient(ITypeSafeClient client, bool ownsClient = false)
```


Create a client that calls &lt;code class="paramref"&gt;client&lt;/code&gt; and does not dispose it.

**Parameters**

| Name | Type | Description |
| --- | --- | --- |
| `client` | [ITypeSafeClient](/api/TypeSafe.AI.Sdk/ITypeSafeClient/) | The TypeSafe client that performs System One requests. |
| `ownsClient` | [bool](https://learn.microsoft.com/dotnet/api/system.boolean) | `true` to dispose &lt;code class="paramref"&gt;client&lt;/code&gt; with this instance when it implements [IDisposable](https://learn.microsoft.com/dotnet/api/system.idisposable). |

[View source](https://github.com/hardkoded/typesafe-sdk-dotnet/blob/main/src/TypeSafe.AI.Sdk.Microsoft.Extensions.AI/TypeSafeDecisionClient.cs#L51)

<a id="TypeSafe_AI_Sdk_TypeSafeDecisionClient__ctor_TypeSafe_AI_Sdk_TypeSafeClientOptions_"></a>

### TypeSafeDecisionClient(TypeSafeClientOptions?)


```csharp
public TypeSafeDecisionClient(TypeSafeClientOptions? options)
```


Create a client that owns a new [TypeSafeClient](/api/TypeSafe.AI.Sdk/TypeSafeClient/).

**Parameters**

| Name | Type | Description |
| --- | --- | --- |
| `options` | [TypeSafeClientOptions](/api/TypeSafe.AI.Sdk/TypeSafeClientOptions/) | Options for the owned client. `null` reads the environment. |

[View source](https://github.com/hardkoded/typesafe-sdk-dotnet/blob/main/src/TypeSafe.AI.Sdk.Microsoft.Extensions.AI/TypeSafeDecisionClient.cs#L69)

## Fields

<a id="TypeSafe_AI_Sdk_TypeSafeDecisionClient_ConfidencePropertyName"></a>

### ConfidencePropertyName


```csharp
public const string ConfidencePropertyName = "confidence"
```


Key on `AdditionalProperties` holding the confidence TypeSafe
reported for a choice or score answer.

**Value:** [string](https://learn.microsoft.com/dotnet/api/system.string)

[View source](https://github.com/hardkoded/typesafe-sdk-dotnet/blob/main/src/TypeSafe.AI.Sdk.Microsoft.Extensions.AI/TypeSafeDecisionClient.cs#L38)

## Methods

<a id="TypeSafe_AI_Sdk_TypeSafeDecisionClient_Dispose_"></a>
<a id="TypeSafe_AI_Sdk_TypeSafeDecisionClient_Dispose"></a>

### Dispose()


```csharp
public void Dispose()
```


Performs application-defined tasks associated with freeing, releasing, or resetting unmanaged resources.

[View source](https://github.com/hardkoded/typesafe-sdk-dotnet/blob/main/src/TypeSafe.AI.Sdk.Microsoft.Extensions.AI/TypeSafeDecisionClient.cs#L147)

<a id="TypeSafe_AI_Sdk_TypeSafeDecisionClient_GetDecisionAsync_"></a>
<a id="TypeSafe_AI_Sdk_TypeSafeDecisionClient_GetDecisionAsync_Microsoft_Extensions_AI_DecisionRequest_Microsoft_Extensions_AI_DecisionOptions_System_Threading_CancellationToken_"></a>

### GetDecisionAsync(DecisionRequest, DecisionOptions?, CancellationToken)


```csharp
public Task<DecisionResponse> GetDecisionAsync(DecisionRequest request, DecisionOptions? options = null, CancellationToken cancellationToken = default)
```


Evaluates all questions against the same request inputs.

**Parameters**

| Name | Type | Description |
| --- | --- | --- |
| `request` | `DecisionRequest` | The owned decision request. |
| `options` | `DecisionOptions` | Optional per-request options. |
| `cancellationToken` | [CancellationToken](https://learn.microsoft.com/dotnet/api/system.threading.cancellationtoken) | The cancellation token to monitor. |

**Returns:** [Task&lt;DecisionResponse&gt;](https://learn.microsoft.com/dotnet/api/system.threading.tasks.task-1) — A response containing one answer per question, in request order.

[View source](https://github.com/hardkoded/typesafe-sdk-dotnet/blob/main/src/TypeSafe.AI.Sdk.Microsoft.Extensions.AI/TypeSafeDecisionClient.cs#L73)

<a id="TypeSafe_AI_Sdk_TypeSafeDecisionClient_GetService_"></a>
<a id="TypeSafe_AI_Sdk_TypeSafeDecisionClient_GetService_System_Type_System_Object_"></a>

### GetService(Type, object?)


```csharp
public object? GetService(Type serviceType, object? serviceKey = null)
```


Asks the `IDecisionClient` for an object of the specified type &lt;code class="paramref"&gt;serviceType&lt;/code&gt;.

**Parameters**

| Name | Type | Description |
| --- | --- | --- |
| `serviceType` | [Type](https://learn.microsoft.com/dotnet/api/system.type) | The type of object being requested. |
| `serviceKey` | [object](https://learn.microsoft.com/dotnet/api/system.object) | An optional key that can be used to help identify the target service. |

**Returns:** [object](https://learn.microsoft.com/dotnet/api/system.object) — The found object, otherwise &lt;a href="https://learn.microsoft.com/dotnet/csharp/language-reference/keywords/null"&gt;null&lt;/a&gt;.

The purpose of this method is to allow for the retrieval of strongly typed services that might be provided by the `IDecisionClient`,
including itself, `DecisionClientMetadata`, or any provider-specific services.

[View source](https://github.com/hardkoded/typesafe-sdk-dotnet/blob/main/src/TypeSafe.AI.Sdk.Microsoft.Extensions.AI/TypeSafeDecisionClient.cs#L112)
