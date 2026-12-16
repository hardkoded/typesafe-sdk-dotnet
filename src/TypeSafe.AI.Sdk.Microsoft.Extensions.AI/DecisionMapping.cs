// Copyright (c) Dario Kondratiuk.
// Licensed under the MIT License.

using System.Collections;
using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.AI;

namespace TypeSafe.AI.Sdk;

internal static class DecisionMapping
{
    internal const string ImagesHeaderName = "TypeSafe-Danger-Zone-Images";

    /// <summary>TypeSafe score questions accept at most this many ordered levels.</summary>
    private const int MaxScoreLevels = 10;

    private const double ProbabilityEpsilon = 1e-9;

    internal static DecisionClientMetadata CreateMetadata(ITypeSafeClient client)
    {
        Uri? uri = null;
        if (Uri.TryCreate(client.BaseUrl, UriKind.Absolute, out var parsed))
        {
            uri = parsed;
        }

        return new DecisionClientMetadata(
            "TypeSafe",
            uri,
            client.DefaultModel,
            [DecisionKind.Binary, DecisionKind.Choice, DecisionKind.Score]
        );
    }

    internal static (SystemOneRequest Request, bool IncludesImages) CreateRequest(
        DecisionRequest request,
        DecisionOptions? options,
        IDecisionClient client
    )
    {
        var includesImages = false;
        var questions = new Dictionary<string, Question>(StringComparer.Ordinal);
        foreach (var question in request.Questions)
        {
            questions[question.Id] = ToQuestion(question, ref includesImages);
        }

        var systemOne = new SystemOneRequest
        {
            Questions = questions,
            Model = string.IsNullOrWhiteSpace(options?.ModelId) ? null : options!.ModelId,
        };
        systemOne.State = BuildState(request, ref includesImages);
        ApplyRawOptions(systemOne, options, client, ref includesImages);
        return (systemOne, includesImages);
    }

    internal static DecisionResponse CreateResponse(DecisionRequest request, SystemOneResult result)
    {
        var answers = new List<DecisionAnswer>(request.Questions.Count);
        foreach (var question in request.Questions)
        {
            if (!result.Answers.TryGetValue(question.Id, out var native) || native is null)
            {
                answers.Add(new UnansweredDecisionAnswer(question.Id, question.Kind));
                continue;
            }

            DecisionAnswer answer;
            try
            {
                answer = ToAnswer(question, native);
            }
            catch (Exception ex) when (ex is ArgumentException or FormatException)
            {
                throw new InvalidOperationException(
                    $"The TypeSafe answer for question '{question.Id}' is invalid: {ex.Message}",
                    ex
                );
            }

            answer.RawRepresentation = native;
            answers.Add(answer);
        }

        return new DecisionResponse(answers)
        {
            ModelId = string.IsNullOrEmpty(result.Model) ? null : result.Model,
            Usage = ToUsage(result.Usage),
            RawRepresentation = result,
        };
    }

    private static Question ToQuestion(DecisionQuestion question, ref bool includesImages)
    {
        switch (question)
        {
            case BinaryDecisionQuestion binary:
                var criteria = ToNoulCriteria(binary, ref includesImages);
                return Question.Noul(
                    ToOptionalContent(
                        binary.Instructions,
                        $"Question '{binary.Id}' instructions",
                        "",
                        ref includesImages
                    ),
                    criteria
                );
            case ChoiceDecisionQuestion choice:
                var labels = new Dictionary<string, object?>(StringComparer.Ordinal);
                foreach (var candidate in choice.Candidates)
                {
                    labels[candidate.Id] = ToOptionalContent(
                        candidate.Description,
                        $"Question '{choice.Id}' candidate '{candidate.Id}'",
                        "",
                        ref includesImages
                    );
                }

                return Question.Choice(
                    ToOptionalContent(
                        choice.Instructions,
                        $"Question '{choice.Id}' instructions",
                        "",
                        ref includesImages
                    ),
                    labels
                );
            case ScoreDecisionQuestion score:
                if (score.Levels.Count > MaxScoreLevels)
                {
                    throw new NotSupportedException(
                        $"Score question '{score.Id}' has {score.Levels.Count} levels. TypeSafe accepts at most {MaxScoreLevels}."
                    );
                }

                var levels = new List<object?>(score.Levels.Count);
                foreach (var level in score.Levels)
                {
                    var description = ToOptionalContent(
                        level.Description,
                        $"Question '{score.Id}' level '{level.Id}'",
                        "",
                        ref includesImages
                    );
                    levels.Add(description ?? level.Id);
                }

                return Question.Score(
                    ToOptionalContent(
                        score.Instructions,
                        $"Question '{score.Id}' instructions",
                        "",
                        ref includesImages
                    ),
                    levels
                );
            default:
                throw new NotSupportedException(
                    $"Decision questions of type '{question.GetType().Name}' aren't supported by TypeSafe. TypeSafe answers binary, choice, and score questions."
                );
        }
    }

    private static NoulCriteria? ToNoulCriteria(
        BinaryDecisionQuestion question,
        ref bool includesImages
    )
    {
        var yes = ToOptionalContent(
            question.TrueDescription,
            $"Question '{question.Id}' true description",
            "",
            ref includesImages
        );
        var no = ToOptionalContent(
            question.FalseDescription,
            $"Question '{question.Id}' false description",
            "",
            ref includesImages
        );
        if (yes is null && no is null)
        {
            return null;
        }

        if (no is null)
        {
            return NoulCriteria.Yes(yes);
        }

        if (yes is null)
        {
            return NoulCriteria.No(no);
        }

        return new NoulCriteria(yes, no);
    }

    private static object? BuildState(DecisionRequest request, ref bool includesImages)
    {
        var parts = ReadContents(request.Contents, "Decision contents", ref includesImages);
        var hasText = false;
        var images = new List<Image>();
        foreach (var part in parts)
        {
            switch (part)
            {
                case string:
                    hasText = true;
                    break;
                case Image image:
                    images.Add(image);
                    break;
                default:
                    throw new InvalidOperationException(
                        $"Unexpected decision content '{part.GetType().Name}'."
                    );
            }
        }

        if (request.State is JsonElement state)
        {
            if (hasText)
            {
                throw new NotSupportedException(
                    "TypeSafe has a single state value, so text contents can't be combined with State. Put the text in State, or omit State and pass the text as contents."
                );
            }

            if (images.Count == 0)
            {
                return state;
            }

            return MergeImages(state, images);
        }

        if (parts.Count == 0)
        {
            throw new ArgumentException(
                "The decision request must provide state, contents, or both.",
                nameof(request)
            );
        }

        return Compose(parts, "\n\n");
    }

    private static object MergeImages(JsonElement state, List<Image> images)
    {
        switch (state.ValueKind)
        {
            case JsonValueKind.String:
                var text = new List<object> { state.GetString() ?? "" };
                text.AddRange(images);
                return TextWithAssets.Join(text, "\n");
            case JsonValueKind.Object:
                var map = new Dictionary<string, object?>(StringComparer.Ordinal);
                foreach (var property in state.EnumerateObject())
                {
                    map[property.Name] = property.Value.Clone();
                }

                var key = ImagePropertyName(map, images.Count);
                map[key] = images.Count == 1 ? images[0] : images;
                return map;
            case JsonValueKind.Array:
                var list = new List<object?>();
                foreach (var item in state.EnumerateArray())
                {
                    list.Add(item.Clone());
                }

                foreach (var image in images)
                {
                    list.Add(image);
                }

                return list;
            default:
                throw new NotSupportedException(
                    $"TypeSafe can attach images to a string, object, or array state. This state is {state.ValueKind}. Put the images in a string, object, or array state, or omit State and pass them as contents."
                );
        }
    }

    private static string ImagePropertyName(Dictionary<string, object?> map, int imageCount)
    {
        var preferred = imageCount == 1 ? "image" : "images";
        if (!map.ContainsKey(preferred))
        {
            return preferred;
        }

        for (var suffix = 2; suffix < 1000; suffix++)
        {
            var name = preferred + suffix.ToString(CultureInfo.InvariantCulture);
            if (!map.ContainsKey(name))
            {
                return name;
            }
        }

        throw new NotSupportedException(
            "TypeSafe can't attach images to this state because the image property names are already in use."
        );
    }

    private static List<object> ReadContents(
        IEnumerable<AIContent>? contents,
        string subject,
        ref bool includesImages
    )
    {
        var parts = new List<object>();
        if (contents is null)
        {
            return parts;
        }

        foreach (var content in contents)
        {
            if (content is null)
            {
                throw new ArgumentException($"{subject} contains a null item.");
            }

            parts.Add(ToPart(content, subject, ref includesImages));
        }

        return parts;
    }

    private static object? ToOptionalContent(
        IEnumerable<AIContent>? contents,
        string subject,
        string separator,
        ref bool includesImages
    )
    {
        var parts = ReadContents(contents, subject, ref includesImages);
        return Compose(parts, separator);
    }

    private static object? Compose(List<object> parts, string separator)
    {
        if (parts.Count == 0)
        {
            return null;
        }

        if (parts.Count == 1)
        {
            return parts[0];
        }

        var images = false;
        foreach (var part in parts)
        {
            if (part is Image)
            {
                images = true;
                break;
            }
        }

        if (!images)
        {
            var builder = new StringBuilder();
            for (var i = 0; i < parts.Count; i++)
            {
                if (i > 0)
                {
                    builder.Append(separator);
                }

                builder.Append(parts[i]);
            }

            return builder.ToString();
        }

        return TextWithAssets.Join(parts, separator);
    }

    private static object ToPart(AIContent content, string subject, ref bool includesImages)
    {
        if (content.RawRepresentation is Image native)
        {
            includesImages = true;
            return native;
        }

        switch (content)
        {
            case TextContent text:
                return text.Text ?? "";
            case DataContent data:
                var image = ToImage(data, subject);
                includesImages = true;
                return image;
            case UriContent uri:
                throw new NotSupportedException(
                    $"{subject} includes a URI ({uri.Uri}). TypeSafe doesn't fetch URIs. Pass PNG or JPEG bytes as DataContent."
                );
            default:
                throw new NotSupportedException(
                    $"{subject} includes {content.GetType().Name}, which TypeSafe decisions can't send. Use text or a PNG or JPEG image."
                );
        }
    }

    private static Image ToImage(DataContent data, string subject)
    {
        var mediaType = MediaTypeBase(data.MediaType);
        if (!mediaType.StartsWith("image/", StringComparison.OrdinalIgnoreCase))
        {
            throw new NotSupportedException(
                $"{subject} includes {mediaType}, which TypeSafe decisions can't send. Use text or a PNG or JPEG image."
            );
        }

        string contentType;
        if (mediaType.Equals("image/png", StringComparison.OrdinalIgnoreCase))
        {
            contentType = "image/png";
        }
        else if (
            mediaType.Equals("image/jpeg", StringComparison.OrdinalIgnoreCase)
            || mediaType.Equals("image/jpg", StringComparison.OrdinalIgnoreCase)
        )
        {
            contentType = "image/jpeg";
        }
        else
        {
            throw new NotSupportedException(
                $"{subject} includes {mediaType}. TypeSafe accepts PNG and JPEG images."
            );
        }

        return new Image(data.Data) { ContentType = contentType };
    }

    private static string MediaTypeBase(string? mediaType)
    {
        if (mediaType is null)
        {
            return "";
        }

        var trimmed = mediaType.Trim();
        if (trimmed.Length == 0)
        {
            return "";
        }

        var end = trimmed.IndexOf(';');
        var type = end >= 0 ? trimmed.Substring(0, end) : trimmed;
        return type.Trim();
    }

    private static void ApplyRawOptions(
        SystemOneRequest request,
        DecisionOptions? options,
        IDecisionClient client,
        ref bool includesImages
    )
    {
        if (options is null)
        {
            return;
        }

        var extra = new Dictionary<string, object?>(StringComparer.Ordinal);
        if (options.RawRepresentationFactory is not null)
        {
            var raw = options.RawRepresentationFactory(client);
            switch (raw)
            {
                case null:
                    break;
                case SystemOneRequest native:
                    if (native.State is not null || native.Assets is { Count: > 0 })
                    {
                        throw new NotSupportedException(
                            "RawRepresentationFactory returned a SystemOneRequest with State or Assets. The decision request supplies those. Return extra JSON fields, or a SystemOneRequest that sets only Model and Extra."
                        );
                    }

                    if (native.Questions is { Count: > 0 })
                    {
                        throw new NotSupportedException(
                            "RawRepresentationFactory returned a SystemOneRequest with Questions. The decision request supplies those. Return extra JSON fields, or a SystemOneRequest that sets only Model and Extra."
                        );
                    }

                    if (request.Model is null && !string.IsNullOrWhiteSpace(native.Model))
                    {
                        request.Model = native.Model;
                    }

                    if (native.Extra is not null)
                    {
                        foreach (var pair in native.Extra)
                        {
                            extra[pair.Key] = pair.Value;
                        }
                    }

                    break;
                case IDictionary<string, object?> map:
                    foreach (var pair in map)
                    {
                        extra[pair.Key] = pair.Value;
                    }

                    break;
                default:
                    throw new NotSupportedException(
                        $"RawRepresentationFactory returned {raw.GetType().Name}, which TypeSafe decisions can't send. Return an IDictionary<string, object?> of extra JSON fields, or a SystemOneRequest that sets only Model and Extra."
                    );
            }
        }

        if (options.AdditionalProperties is { Count: > 0 })
        {
            foreach (var pair in options.AdditionalProperties)
            {
                extra[pair.Key] = pair.Value;
            }
        }

        if (extra.Count == 0)
        {
            return;
        }

        foreach (var key in extra.Keys)
        {
            if (key is "state" or "questions" or "model" or "assets")
            {
                throw new NotSupportedException(
                    $"Additional decision properties can't set '{key}'. Use the decision request, or DecisionOptions.ModelId for the model."
                );
            }
        }

        foreach (var pair in extra)
        {
            if (ContainsImage(pair.Value))
            {
                includesImages = true;
                break;
            }
        }

        request.Extra = extra;
    }

    private static bool ContainsImage(object? value)
    {
        switch (value)
        {
            case null or string or JsonElement or JsonNode:
                return false;
            case Image:
            case TextWithAssets:
                return true;
            case IDictionary<string, object?> map:
                foreach (var pair in map)
                {
                    if (ContainsImage(pair.Value))
                    {
                        return true;
                    }
                }

                return false;
            case IEnumerable sequence:
                foreach (var item in sequence)
                {
                    if (ContainsImage(item))
                    {
                        return true;
                    }
                }

                return false;
            default:
                return false;
        }
    }

    private static DecisionAnswer ToAnswer(DecisionQuestion question, Answer native)
    {
        switch (question)
        {
            case BinaryDecisionQuestion when native is NoulAnswer noul:
                return new BinaryDecisionAnswer(question.Id, ClampProbability(noul.Noul));
            case ChoiceDecisionQuestion when native is ChoiceAnswer choice:
                return ToChoice(question.Id, choice);
            case ScoreDecisionQuestion score when native is ScoreAnswer scored:
                return ToScore(score, scored);
            default:
                throw new InvalidOperationException(
                    $"The TypeSafe answer for question '{question.Id}' is {native.Type}, not {ExpectedAnswer(question)}."
                );
        }
    }

    private static string ExpectedAnswer(DecisionQuestion question)
    {
        switch (question)
        {
            case BinaryDecisionQuestion:
                return "noul";
            case ChoiceDecisionQuestion:
                return "choice";
            case ScoreDecisionQuestion:
                return "score";
            default:
                return question.Kind.ToString();
        }
    }

    private static ChoiceDecisionAnswer ToChoice(string questionId, ChoiceAnswer choice)
    {
        var probabilities = new List<DecisionProbability>(choice.Probabilities.Count);
        foreach (var pair in choice.Probabilities)
        {
            probabilities.Add(new DecisionProbability(pair.Key, ClampProbability(pair.Value)));
        }

        var answer = new ChoiceDecisionAnswer(questionId, choice.Choice, probabilities);
        SetConfidence(answer, choice.ReportedConfidence);
        return answer;
    }

    private static ScoreDecisionAnswer ToScore(ScoreDecisionQuestion question, ScoreAnswer score)
    {
        var probabilities = new List<DecisionProbability>(score.Probabilities.Count);
        foreach (var pair in score.Probabilities)
        {
            if (
                !int.TryParse(
                    pair.Key,
                    NumberStyles.None,
                    CultureInfo.InvariantCulture,
                    out var position
                )
                || position < 0
                || position >= question.Levels.Count
            )
            {
                throw new InvalidOperationException(
                    $"The TypeSafe score answer for question '{question.Id}' has probability key '{pair.Key}', which isn't a level index from 0 to {question.Levels.Count - 1}."
                );
            }

            probabilities.Add(
                new DecisionProbability(question.Levels[position].Id, ClampProbability(pair.Value))
            );
        }

        var answer = new ScoreDecisionAnswer(
            question.Id,
            ClampScore(score.Score, question.Levels.Count),
            probabilities
        );
        SetConfidence(answer, score.ReportedConfidence);
        return answer;
    }

    private static void SetConfidence(DecisionAnswer answer, double? confidence)
    {
        if (confidence is not double value)
        {
            return;
        }

        answer.AdditionalProperties = new AdditionalPropertiesDictionary
        {
            [TypeSafeDecisionClient.ConfidencePropertyName] = value,
        };
    }

    private static double ClampProbability(double value)
    {
        if (
            !double.IsNaN(value)
            && !double.IsInfinity(value)
            && value > -ProbabilityEpsilon
            && value < 1d + ProbabilityEpsilon
        )
        {
            if (value < 0d)
            {
                return 0d;
            }

            if (value > 1d)
            {
                return 1d;
            }
        }

        return value;
    }

    private static double ClampScore(double score, int levelCount)
    {
        var max = levelCount - 1d;
        if (
            !double.IsNaN(score)
            && !double.IsInfinity(score)
            && score > -ProbabilityEpsilon
            && score < max + ProbabilityEpsilon
        )
        {
            if (score < 0d)
            {
                return 0d;
            }

            if (score > max)
            {
                return max;
            }
        }

        return score;
    }

    private static UsageDetails ToUsage(Usage usage)
    {
        long? input = usage.InputTokens;
        long? output = usage.OutputTokens;
        long? total = null;
        if (input is long inputCount && output is long outputCount)
        {
            total = inputCount + outputCount;
        }

        return new UsageDetails
        {
            InputTokenCount = input,
            OutputTokenCount = output,
            TotalTokenCount = total,
        };
    }
}
