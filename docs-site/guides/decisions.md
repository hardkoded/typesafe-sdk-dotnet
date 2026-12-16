# Decisions

`IDecisionClient` is the experimental decision API in `Microsoft.Extensions.AI` 11.1.0. It asks binary, choice, and score questions and returns a probability for each option. TypeSafe answers those questions through System One. The adapter lives in its own package so `TypeSafe.AI.Sdk` does not depend on an experimental API.

## Install

```bash
dotnet add package TypeSafe.AI.Sdk.Microsoft.Extensions.AI
dotnet add package Microsoft.Extensions.AI
```

`TypeSafe.AI.Sdk.Microsoft.Extensions.AI` references `Microsoft.Extensions.AI.Abstractions`. Typed `DecisionDefinition<T>`, `AddDecisionClient`, and middleware such as `UseLogging` are in `Microsoft.Extensions.AI`. The decision types are marked `MEAI001`. A project that calls them suppresses that warning, or marks its own API experimental:

```xml
<NoWarn>$(NoWarn);MEAI001</NoWarn>
```

## Ask a typed decision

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
        new("low", "Can wait for normal processing."),
        new("medium", "Should be handled today."),
        new("high", "Needs immediate attention."),
    ]);
});

DecisionResponse<TicketDecision> response = await client.GetDecisionAsync(
    new SupportTicket("T-1001", "I cannot sign in after resetting my password."),
    definition);

Console.WriteLine(response.Result.Category);
Console.WriteLine(response.Result.RefundProbability);
Console.WriteLine(response.Result.Urgency);
Console.WriteLine($"{response.ModelId} {response.Usage?.InputTokenCount}");
```

`AsIDecisionClient` does not dispose the `TypeSafeClient`. `new TypeSafeDecisionClient(options)` creates a client and disposes it with the decision client.

`samples/TypeSafe.AI.Sdk.DecisionSample` runs the same shape of request. Set `TYPESAFE_API_KEY` first.

## How questions map

| `IDecisionClient` | TypeSafe | Answer |
| --- | --- | --- |
| `BinaryDecisionQuestion` | Noul | `BinaryDecisionAnswer.TrueProbability` is P(yes) |
| `ChoiceDecisionQuestion` | Choice, candidate id to description | `SelectedCandidateId` and probabilities keyed by candidate id |
| `ScoreDecisionQuestion` | Score, level descriptions in order | `Score` is the API's expected score. Probabilities are keyed by level id, converted from the `"0"`, `"1"`, … indexes TypeSafe returns |

True and false descriptions on a binary question become Noul criteria. A score level's description is what the model reads. A level id is sent only when that description is missing. More than 10 score levels throw `NotSupportedException` before the call. The TypeSafe API's documented limit is 10.

`DecisionOptions.ModelId` selects the model for that call. The response `ModelId` is the model the API reports. `Usage` carries `input_tokens` and `output_tokens`. When both are present, `TotalTokenCount` is their sum.

Choice and score confidence, when the API reports it, is `AdditionalProperties["confidence"]` (`TypeSafeDecisionClient.ConfidencePropertyName`). Noul has no separate confidence. The TypeSafe answer object is `RawRepresentation` on each answer, and the `SystemOneResult` is `RawRepresentation` on the response.

`DecisionOptions.AdditionalProperties`, and a `RawRepresentationFactory` that returns `IDictionary<string, object?>` or a `SystemOneRequest` with only `Model` and `Extra`, are forwarded as extra JSON fields. `state`, `questions`, `model`, and `assets` are reserved and throw.

## Images and other contents

PNG and JPEG `DataContent` is a TypeSafe image. The call sets `TypeSafe-Danger-Zone-Images: true`. An `Image` placed on `AIContent.RawRepresentation` is sent as that image.

Where the image goes:

| Request | State TypeSafe receives |
| --- | --- |
| Image contents, no state | The image, or several images joined in order |
| String state plus images | The text, with the images in it |
| Object state plus images | The same object, plus `image` (one image) or `images` (several). A name already in use becomes `image2`, `images2`, and so on |
| Array state plus images | The same array, with the images appended |
| Text contents, no state | One string, or several text parts joined with a blank line |
| Text contents and a state | `NotSupportedException`. System One has one state value |

Audio, other image formats, `UriContent`, and any other content type throw `NotSupportedException`. Nothing is dropped.

Box questions are a TypeSafe question, and `IDecisionClient` has no box question. Ask those with `Question.Box` on `ITypeSafeClient`.

## When a question is not answered

System One does not report a refusal. If the response omits a question, that answer is `UnansweredDecisionAnswer` with `Reason` left unset. The other answers are still returned. The typed `GetDecisionAsync` throws `DecisionUnansweredException` when any question it needs is unanswered.

An HTTP error, a timeout, or a malformed answer fails the whole call. A probability far outside 0 to 1, or a score probability key that is not a level index, throws `InvalidOperationException`. Values that are only a rounding error past 0 or 1 are clamped so a valid answer is not rejected.

## Dependency injection

```csharp
services.AddTypeSafeDecisionClient(options =>
{
    options.ApiKey = builder.Configuration["TYPESAFE_API_KEY"];
});
```

That registers `ITypeSafeClient` and a singleton `IDecisionClient`. For the decision pipeline, register the client yourself and pass it to `AddDecisionClient`:

```csharp
services.AddTypeSafeClient(options =>
{
    options.ApiKey = builder.Configuration["TYPESAFE_API_KEY"];
});
services.AddDecisionClient(sp => sp.GetRequiredService<ITypeSafeClient>().AsIDecisionClient())
    .UseLogging();
```

Use one of those registrations. Calling both adds two `IDecisionClient` services.
