# TypeSafe.AI.Sdk API cheat sheet

Package: `TypeSafe.AI.Sdk`  
Namespace: `TypeSafe.AI.Sdk`  
DI: `TypeSafe.AI.Sdk.DependencyInjection.AddTypeSafeClient`

## Types

- `TypeSafeClient` / `ITypeSafeClient`
  - `SystemOneAsync(SystemOneRequest | state+questions, RequestOptions?, CancellationToken)`
  - `SystemOneWithResponseAsync` → `TypeSafeResponse<T>` (`Data`, `Response`, `RequestId`)
  - `Models.ListAsync` / `ListWithResponseAsync`
- `Question.Choice` / `Question.Score` / `Question.Noul` (Choice criteria: tuple pairs or a dictionary)
- `Question.Map` — name/question pairs → `Dictionary<string, Question>`
- `Image` (`new Image(bytes)`, `Image.FromFile`, `Image.FromBase64`), `TextWithAssets.From($"...{image}...")` / `TextWithAssets.Join`, `SystemOneRequest.Assets` — experimental images, sent as `multipart/form-data`; opt in with the `TypeSafe-Danger-Zone-Images: true` header; optional `Image.PartName` / `FileName` / `ContentType` set the multipart part name (default `asset-N`, unique, not `request`), its filename (default: part name) and its content type (default: sniffed)
- `SystemOneResult.GetChoice` / `GetScore` / `GetNoul` / `Get<T>`
- `RetryPolicy`, `RequestOptions`, `TypeSafeClientOptions`, `Env`, `SdkVersion`

## Headers sent

`Authorization: Bearer …`, `Accept: application/json`, `User-Agent` / `X-TypeSafe-SDK: typesafe-sdk-dotnet/{version}`, `X-TypeSafe-Runtime: dotnet/{version} ({os}; {arch})`, `X-TypeSafe-Retry-Count` on retries, `Content-Encoding: zstd` on bodies of 1 KiB or more (disable with `Compression = false`).

## Decisions

Package: `TypeSafe.AI.Sdk.Microsoft.Extensions.AI` (also reference `Microsoft.Extensions.AI` for `DecisionDefinition<T>` and `AddDecisionClient`).

- `ITypeSafeClient.AsIDecisionClient()` → `TypeSafeDecisionClient` (does not dispose the inner client)
- `new TypeSafeDecisionClient(TypeSafeClientOptions?)` owns and disposes its client
- `AddTypeSafeDecisionClient` registers `ITypeSafeClient` and a singleton `IDecisionClient`
- Binary / choice / score → Noul / Choice / Score. Score levels above 10 throw `NotSupportedException`
- Missing answer → `UnansweredDecisionAnswer` with no reason. Confidence for choice and score is `AdditionalProperties["confidence"]`
- PNG and JPEG contents are images. The call adds `TypeSafe-Danger-Zone-Images: true`

## Endpoints

- `POST {base}/v1/systemone`
- `GET {base}/v1/models`
