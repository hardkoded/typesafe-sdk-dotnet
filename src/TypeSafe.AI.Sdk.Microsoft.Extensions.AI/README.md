# TypeSafe.AI.Sdk.Microsoft.Extensions.AI

Experimental [`IDecisionClient`](https://devblogs.microsoft.com/dotnet/decisions-dotnet-preview/) for [TypeSafe AI](https://typesafe.ai), built on [`TypeSafe.AI.Sdk`](https://www.nuget.org/packages/TypeSafe.AI.Sdk).

This package is separate from `TypeSafe.AI.Sdk`. `Microsoft.Extensions.AI` 11.1.0 marks the decision APIs experimental (`MEAI001`), and the core SDK stays free of that dependency. This is not an official TypeSafe product.

```bash
dotnet add package TypeSafe.AI.Sdk.Microsoft.Extensions.AI
dotnet add package Microsoft.Extensions.AI
```

`Microsoft.Extensions.AI` is the package that adds typed `DecisionDefinition<T>`, `AddDecisionClient`, and middleware. This package references `Microsoft.Extensions.AI.Abstractions` only.

```csharp
using Microsoft.Extensions.AI;
using TypeSafe.AI.Sdk;

using var typesafe = new TypeSafeClient();
using IDecisionClient client = typesafe.AsIDecisionClient();

var definition = DecisionDefinition<TicketDecision>.Create(builder =>
{
    builder.Choice(result => result.Category);
    builder.BinaryProbability(result => result.RefundProbability, "Is the customer asking for a refund?");
    builder.ExpectedScore(result => result.Urgency,
    [
        new("low", "Can wait."),
        new("medium", "Today."),
        new("high", "Now."),
    ]);
});

DecisionResponse<TicketDecision> response = await client.GetDecisionAsync(
    new { document = "I was charged twice. Please fix this ASAP." },
    definition);
```

Binary maps to Noul, choice to Choice, and score to Score, in one System One call. A missing answer is an `UnansweredDecisionAnswer`. System One does not report refusals, so `Reason` is unset. HTTP and transport failures throw the usual `TypeSafeException` types.

PNG and JPEG `DataContent` is sent as a TypeSafe image, with `TypeSafe-Danger-Zone-Images: true` added for that call. Other media, including audio, throws `NotSupportedException`. Text contents are the state when the request has no state. Text contents together with `State` throw, because System One has one state value. Score questions with more than 10 levels throw before the call.

Choice and score confidence, when the API reports it, is on `AdditionalProperties` under `TypeSafeDecisionClient.ConfidencePropertyName` (`"confidence"`).

```csharp
services.AddTypeSafeDecisionClient(options =>
{
    options.ApiKey = builder.Configuration["TYPESAFE_API_KEY"];
});

// Logging and other decision middleware use the Microsoft.Extensions.AI pipeline instead:
services.AddTypeSafeClient();
services.AddDecisionClient(sp => sp.GetRequiredService<ITypeSafeClient>().AsIDecisionClient())
    .UseLogging();
```

Targets `net10.0` and `netstandard2.0`. Guide: https://www.hardkoded.com/typesafe-sdk-dotnet/decisions/
