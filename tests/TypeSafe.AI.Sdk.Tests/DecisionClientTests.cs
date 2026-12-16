// Copyright (c) Dario Kondratiuk.
// Licensed under the MIT License.

using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using TypeSafe.AI.Sdk;
using TypeSafe.AI.Sdk.DependencyInjection;
using Xunit;

namespace TypeSafe.AI.Sdk.Tests;

public sealed class DecisionClientTests
{
    private static readonly byte[] s_pngBytes =
    {
        0x89,
        0x50,
        0x4E,
        0x47,
        0x0D,
        0x0A,
        0x1A,
        0x0A,
        1,
        2,
        3,
        0xFF,
    };

    [Fact]
    public async Task Maps_binary_choice_and_score_and_reads_model_usage_and_confidence()
    {
        var handler = ScriptedHandler.Json(
            new
            {
                model = "jev-1",
                answers = new
                {
                    refund = new { type = "noul", noul = 0.25 },
                    category = new
                    {
                        type = "choice",
                        choice = "billing",
                        probabilities = new { billing = 0.9, technical = 0.1 },
                        confidence = 0.8,
                    },
                    urgency = new
                    {
                        type = "score",
                        score = 1.5,
                        probabilities = new Dictionary<string, double>
                        {
                            ["0"] = 0.2,
                            ["1"] = 0.3,
                            ["2"] = 0.5,
                        },
                        confidence = 0.4,
                    },
                },
                usage = new { input_tokens = 11, output_tokens = 2 },
            }
        );
        using var client = Client(handler);

        var response = await client.GetDecisionAsync(
            new DecisionRequest([
                new BinaryDecisionQuestion(
                    "refund",
                    "Is the customer asking for a refund?",
                    "They want money back.",
                    "They do not."
                ),
                new ChoiceDecisionQuestion(
                    "category",
                    [
                        new DecisionCandidate("billing", "Payments"),
                        new DecisionCandidate("technical", "Bugs"),
                    ],
                    "Classify the ticket."
                ),
                new ScoreDecisionQuestion(
                    "urgency",
                    [
                        new DecisionScoreLevel("low", "can wait"),
                        new DecisionScoreLevel("medium", "today"),
                        new DecisionScoreLevel("high", "now"),
                    ],
                    "How urgent is it?"
                ),
            ])
            {
                State = JsonSerializer.SerializeToElement(
                    new { document = "I was charged twice." }
                ),
            },
            new DecisionOptions { ModelId = "jev-preview" }
        );

        var json = handler.Requests[0].Body!.Value;
        Assert.Equal("jev-preview", json.GetProperty("model").GetString());
        Assert.Equal(
            "I was charged twice.",
            json.GetProperty("state").GetProperty("document").GetString()
        );
        var questions = json.GetProperty("questions");
        Assert.Equal("noul", questions.GetProperty("refund").GetProperty("type").GetString());
        Assert.Equal(
            "Is the customer asking for a refund?",
            questions.GetProperty("refund").GetProperty("instructions").GetString()
        );
        Assert.Equal(
            "They want money back.",
            questions.GetProperty("refund").GetProperty("criteria").GetProperty("true").GetString()
        );
        Assert.Equal(
            "They do not.",
            questions.GetProperty("refund").GetProperty("criteria").GetProperty("false").GetString()
        );
        Assert.Equal("choice", questions.GetProperty("category").GetProperty("type").GetString());
        Assert.Equal(
            "Payments",
            questions
                .GetProperty("category")
                .GetProperty("criteria")
                .GetProperty("billing")
                .GetString()
        );
        Assert.Equal(
            "Bugs",
            questions
                .GetProperty("category")
                .GetProperty("criteria")
                .GetProperty("technical")
                .GetString()
        );
        Assert.Equal("score", questions.GetProperty("urgency").GetProperty("type").GetString());
        Assert.Equal(
            ["can wait", "today", "now"],
            questions
                .GetProperty("urgency")
                .GetProperty("criteria")
                .EnumerateArray()
                .Select(item => item.GetString()!)
                .ToArray()
        );
        Assert.False(handler.Requests[0].Headers.ContainsKey("TypeSafe-Danger-Zone-Images"));

        var binary = Assert.IsType<BinaryDecisionAnswer>(response.GetAnswer("refund"));
        Assert.Equal(0.25, binary.TrueProbability);
        Assert.Null(binary.AdditionalProperties);
        var choice = Assert.IsType<ChoiceDecisionAnswer>(response.GetAnswer("category"));
        Assert.Equal("billing", choice.SelectedCandidateId);
        Assert.Equal(0.9, choice.Probabilities.Single(item => item.Id == "billing").Value);
        Assert.Equal(0.8, choice.AdditionalProperties!["confidence"]);
        var score = Assert.IsType<ScoreDecisionAnswer>(response.GetAnswer("urgency"));
        Assert.Equal(1.5, score.Score);
        Assert.Equal(
            ["low", "medium", "high"],
            score.Probabilities.Select(item => item.Id).ToArray()
        );
        Assert.Equal(0.5, score.Probabilities.Single(item => item.Id == "high").Value);
        Assert.Equal(0.4, score.AdditionalProperties!["confidence"]);
        Assert.Equal(
            ["refund", "category", "urgency"],
            response.Answers.Select(item => item.QuestionId).ToArray()
        );
        Assert.Equal("jev-1", response.ModelId);
        Assert.Equal(11, response.Usage!.InputTokenCount);
        Assert.Equal(2, response.Usage.OutputTokenCount);
        Assert.Equal(13, response.Usage.TotalTokenCount);
        Assert.IsType<SystemOneResult>(response.RawRepresentation);
        Assert.IsType<ChoiceAnswer>(choice.RawRepresentation);
    }

    [Fact]
    public async Task Missing_answer_is_unanswered_and_the_other_answer_is_kept()
    {
        var handler = ScriptedHandler.Json(
            new
            {
                model = "m",
                answers = new { kept = new { type = "noul", noul = 0.75 } },
                usage = new { input_tokens = 1, output_tokens = 0 },
            }
        );
        using var client = Client(handler);

        var response = await client.GetDecisionAsync(
            new DecisionRequest([
                new BinaryDecisionQuestion("kept", "Keep this?"),
                new BinaryDecisionQuestion("dropped", "Drop this?"),
            ])
            {
                State = JsonSerializer.SerializeToElement("ticket"),
            }
        );

        Assert.Equal(
            0.75,
            Assert.IsType<BinaryDecisionAnswer>(response.GetAnswer("kept")).TrueProbability
        );
        var unanswered = Assert.IsType<UnansweredDecisionAnswer>(response.GetAnswer("dropped"));
        Assert.Equal(DecisionKind.Binary, unanswered.Kind);
        Assert.Null(unanswered.Reason);
    }

    [Fact]
    public async Task Mismatched_answer_type_throws_and_is_not_guessed()
    {
        var handler = ScriptedHandler.Json(
            new
            {
                model = "m",
                answers = new
                {
                    q = new
                    {
                        type = "choice",
                        choice = "yes",
                        probabilities = new { yes = 1.0 },
                    },
                },
            }
        );
        using var client = Client(handler);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            client.GetDecisionAsync(BinaryRequest())
        );
        Assert.Contains("not noul", ex.Message);
    }

    [Fact]
    public async Task Probability_just_outside_the_unit_interval_is_clamped()
    {
        var handler = new ScriptedHandler(
            (_, _) =>
                ScriptedHandler.JsonResponse(
                    """
                    {"model":"m","answers":{"q":{"type":"noul","noul":1.0000000002}},"usage":{}}
                    """
                )
        );
        using var client = Client(handler);

        var response = await client.GetDecisionAsync(BinaryRequest());

        Assert.Equal(
            1d,
            Assert.IsType<BinaryDecisionAnswer>(response.GetAnswer("q")).TrueProbability
        );
    }

    [Fact]
    public async Task Probability_far_outside_the_unit_interval_fails()
    {
        var handler = ScriptedHandler.Json(
            new { model = "m", answers = new { q = new { type = "noul", noul = 1.5 } } }
        );
        using var client = Client(handler);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            client.GetDecisionAsync(BinaryRequest())
        );
        Assert.Contains("invalid", ex.Message);
    }

    [Fact]
    public async Task Score_probability_keys_must_be_level_indexes()
    {
        var handler = ScriptedHandler.Json(
            new
            {
                model = "m",
                answers = new
                {
                    urgency = new
                    {
                        type = "score",
                        score = 0,
                        probabilities = new Dictionary<string, double> { ["nope"] = 1 },
                    },
                },
            }
        );
        using var client = Client(handler);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            client.GetDecisionAsync(ScoreRequest())
        );
        Assert.Contains("nope", ex.Message);
    }

    [Fact]
    public async Task Typed_decision_binds_probabilities_back_to_the_record()
    {
        var selected = new string?[1];
        var handler = new ScriptedHandler(
            (recorded, _) =>
            {
                var json = recorded.Body!.Value;
                var answers = new JsonObject();
                foreach (var question in json.GetProperty("questions").EnumerateObject())
                {
                    var type = question.Value.GetProperty("type").GetString();
                    answers[question.Name] = type switch
                    {
                        "noul" => new JsonObject { ["type"] = "noul", ["noul"] = 0.25 },
                        "choice" => ChoiceAnswer(question.Value, selected),
                        "score" => ScoreAnswer(question.Value),
                        _ => throw new InvalidOperationException(type),
                    };
                }

                var body = new JsonObject
                {
                    ["model"] = "jev-latest",
                    ["answers"] = answers,
                    ["usage"] = new JsonObject { ["input_tokens"] = 20, ["output_tokens"] = 0 },
                };
                return ScriptedHandler.JsonResponse(body.ToJsonString());
            }
        );
        using var client = Client(handler);
        var definition = DecisionDefinition<TicketDecision>.Create(builder =>
        {
            builder.Choice(result => result.Category);
            builder.BinaryProbability(
                result => result.RefundProbability,
                "Is the customer asking for a refund?"
            );
            builder.ExpectedScore(
                result => result.Urgency,
                [
                    new DecisionScoreLevel("low", "Can wait."),
                    new DecisionScoreLevel("medium", "Today."),
                    new DecisionScoreLevel("high", "Now."),
                ]
            );
        });

        var response = await client.GetDecisionAsync(
            new SupportTicket("T-1", "I was charged twice. Refund one charge today."),
            definition
        );

        Assert.NotNull(selected[0]);
        Assert.Equal(selected[0], response.Result.Category.ToString(), ignoreCase: true);
        Assert.Equal(0.25, response.Result.RefundProbability);
        Assert.Equal(2d, response.Result.Urgency);
        Assert.Equal("jev-latest", response.ModelId);
        Assert.Equal(20, response.Usage!.InputTokenCount);
    }

    [Fact]
    public async Task Png_image_with_string_state_is_sent_as_an_image_and_opts_in()
    {
        var handler = ScriptedHandler.Json(NoulBody());
        using var client = Client(handler);

        await client.GetDecisionAsync(
            new DecisionRequest([new BinaryDecisionQuestion("damaged", "Is it damaged?")])
            {
                State = JsonSerializer.SerializeToElement("Please look"),
                Contents = [new DataContent(s_pngBytes, "image/png")],
            }
        );

        var recorded = handler.Requests[0];
        Assert.Equal("true", recorded.Headers["TypeSafe-Danger-Zone-Images"]);
        Assert.Contains("multipart/form-data", recorded.Headers["Content-Type"]);
        Assert.Contains("Please look", recorded.BodyText);
        Assert.Contains("image:", recorded.BodyText);
        Assert.Contains("image/png", recorded.BodyText);
    }

    [Fact]
    public async Task Image_only_contents_become_the_state()
    {
        var handler = ScriptedHandler.Json(NoulBody());
        using var client = Client(handler);

        await client.GetDecisionAsync(
            new DecisionRequest([new BinaryDecisionQuestion("q", "What is this?")])
            {
                Contents = [new DataContent(s_pngBytes, "image/jpeg")],
            }
        );

        Assert.Equal("true", handler.Requests[0].Headers["TypeSafe-Danger-Zone-Images"]);
        Assert.Contains("image:", handler.Requests[0].BodyText);
        Assert.Contains("image/jpeg", handler.Requests[0].BodyText);
    }

    [Fact]
    public async Task Object_state_gains_an_image_property_without_dropping_fields()
    {
        var handler = ScriptedHandler.Json(NoulBody());
        using var client = Client(handler);
        using var document = JsonDocument.Parse("{\"ticket\":\"hello\",\"image\":\"keep\"}");

        await client.GetDecisionAsync(
            new DecisionRequest([new BinaryDecisionQuestion("q", "Yes?")])
            {
                State = document.RootElement.Clone(),
                Contents = [new DataContent(s_pngBytes, "image/png")],
            }
        );

        var body = handler.Requests[0].BodyText!;
        Assert.Contains("hello", body);
        Assert.Contains("keep", body);
        Assert.Contains("image2", body);
        Assert.Contains("image:", body);
    }

    [Fact]
    public async Task Array_state_appends_images()
    {
        var handler = ScriptedHandler.Json(NoulBody());
        using var client = Client(handler);
        using var document = JsonDocument.Parse("[\"a\"]");

        await client.GetDecisionAsync(
            new DecisionRequest([new BinaryDecisionQuestion("q", "Yes?")])
            {
                State = document.RootElement.Clone(),
                Contents = [new DataContent(s_pngBytes, "image/png")],
            }
        );

        Assert.Contains("\"a\"", handler.Requests[0].BodyText);
        Assert.Contains("image:", handler.Requests[0].BodyText);
    }

    [Fact]
    public async Task Text_contents_without_state_are_joined()
    {
        var handler = ScriptedHandler.Json(NoulBody());
        using var client = Client(handler);

        await client.GetDecisionAsync(
            new DecisionRequest([new BinaryDecisionQuestion("q", "Yes?")])
            {
                Contents = [new TextContent("one"), new TextContent("two")],
            }
        );

        Assert.Equal(
            "one\n\ntwo",
            handler.Requests[0].Body!.Value.GetProperty("state").GetString()
        );
    }

    [Fact]
    public async Task Json_state_is_forwarded_unchanged()
    {
        var handler = ScriptedHandler.Json(NoulBody());
        using var client = Client(handler);
        using var document = JsonDocument.Parse("{\"n\":1.0,\"ok\":true}");

        await client.GetDecisionAsync(
            new DecisionRequest([new BinaryDecisionQuestion("q", "Yes?")])
            {
                State = document.RootElement.Clone(),
            }
        );

        var state = handler.Requests[0].Body!.Value.GetProperty("state");
        Assert.Equal(1.0, state.GetProperty("n").GetDouble());
        Assert.True(state.GetProperty("ok").GetBoolean());
    }

    [Theory]
    [InlineData("image/webp")]
    [InlineData("audio/wav")]
    public async Task Unsupported_media_throws_before_the_request_is_sent(string mediaType)
    {
        var handler = ScriptedHandler.Json(NoulBody());
        using var client = Client(handler);

        var ex = await Assert.ThrowsAsync<NotSupportedException>(() =>
            client.GetDecisionAsync(
                new DecisionRequest([new BinaryDecisionQuestion("q", "Yes?")])
                {
                    Contents = [new DataContent(s_pngBytes, mediaType)],
                }
            )
        );

        Assert.Contains("PNG", ex.Message);
        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task Uri_content_is_rejected()
    {
        var handler = ScriptedHandler.Json(NoulBody());
        using var client = Client(handler);

        var ex = await Assert.ThrowsAsync<NotSupportedException>(() =>
            client.GetDecisionAsync(
                new DecisionRequest([new BinaryDecisionQuestion("q", "Yes?")])
                {
                    Contents = [new UriContent("https://example.com/a.png", "image/png")],
                }
            )
        );

        Assert.Contains("URI", ex.Message);
        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task Text_contents_cannot_be_combined_with_state()
    {
        var handler = ScriptedHandler.Json(NoulBody());
        using var client = Client(handler);

        await Assert.ThrowsAsync<NotSupportedException>(() =>
            client.GetDecisionAsync(
                new DecisionRequest([new BinaryDecisionQuestion("q", "Yes?")])
                {
                    State = JsonSerializer.SerializeToElement("hello"),
                    Contents = [new TextContent("extra")],
                }
            )
        );
        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task Images_cannot_be_attached_to_a_number_state()
    {
        var handler = ScriptedHandler.Json(NoulBody());
        using var client = Client(handler);

        await Assert.ThrowsAsync<NotSupportedException>(() =>
            client.GetDecisionAsync(
                new DecisionRequest([new BinaryDecisionQuestion("q", "Yes?")])
                {
                    State = JsonSerializer.SerializeToElement(1),
                    Contents = [new DataContent(s_pngBytes, "image/png")],
                }
            )
        );
        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task Request_without_state_or_contents_throws()
    {
        var handler = ScriptedHandler.Json(NoulBody());
        using var client = Client(handler);

        await Assert.ThrowsAsync<ArgumentException>(() =>
            client.GetDecisionAsync(new DecisionRequest([new BinaryDecisionQuestion("q", "Yes?")]))
        );
        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task More_than_ten_score_levels_are_rejected()
    {
        var handler = ScriptedHandler.Json(NoulBody());
        using var client = Client(handler);
        var levels = Enumerable
            .Range(0, 11)
            .Select(index => new DecisionScoreLevel($"l{index}", $"Level {index}"))
            .ToArray();

        var ex = await Assert.ThrowsAsync<NotSupportedException>(() =>
            client.GetDecisionAsync(
                new DecisionRequest([new ScoreDecisionQuestion("urgency", levels, "How urgent?")])
                {
                    State = JsonSerializer.SerializeToElement("ticket"),
                }
            )
        );

        Assert.Contains("10", ex.Message);
        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task Image_inside_instructions_opts_in()
    {
        var handler = ScriptedHandler.Json(NoulBody());
        using var client = Client(handler);

        await client.GetDecisionAsync(
            new DecisionRequest([
                new BinaryDecisionQuestion(
                    "q",
                    [new TextContent("See "), new DataContent(s_pngBytes, "image/png")]
                ),
            ])
            {
                State = JsonSerializer.SerializeToElement("ticket"),
            }
        );

        Assert.Equal("true", handler.Requests[0].Headers["TypeSafe-Danger-Zone-Images"]);
        Assert.Contains("See ", handler.Requests[0].BodyText);
        Assert.Contains("image:", handler.Requests[0].BodyText);
    }

    [Fact]
    public async Task Native_image_raw_representation_is_passed_through()
    {
        var handler = ScriptedHandler.Json(NoulBody());
        using var client = Client(handler);
        var photo = new Image(s_pngBytes) { ContentType = "image/png", PartName = "photo" };
        var content = new DataContent(s_pngBytes, "image/png") { RawRepresentation = photo };

        await client.GetDecisionAsync(
            new DecisionRequest([new BinaryDecisionQuestion("q", "Yes?")]) { Contents = [content] }
        );

        Assert.Contains("photo", handler.Requests[0].BodyText);
        Assert.Contains(photo.ToString().Trim('<', '>'), handler.Requests[0].BodyText);
    }

    [Fact]
    public async Task Additional_properties_are_forwarded_and_reserved_keys_throw()
    {
        var handler = ScriptedHandler.Json(NoulBody());
        using var client = Client(handler);

        await client.GetDecisionAsync(
            BinaryRequest(),
            new DecisionOptions
            {
                AdditionalProperties = new AdditionalPropertiesDictionary { ["trace"] = "abc" },
                RawRepresentationFactory = _ => new Dictionary<string, object?>
                {
                    ["experiment"] = "on",
                },
            }
        );

        var json = handler.Requests[0].Body!.Value;
        Assert.Equal("abc", json.GetProperty("trace").GetString());
        Assert.Equal("on", json.GetProperty("experiment").GetString());

        await Assert.ThrowsAsync<NotSupportedException>(() =>
            client.GetDecisionAsync(
                BinaryRequest(),
                new DecisionOptions
                {
                    AdditionalProperties = new AdditionalPropertiesDictionary
                    {
                        ["state"] = "nope",
                    },
                }
            )
        );
    }

    [Fact]
    public async Task Http_errors_fail_the_call()
    {
        var handler = ScriptedHandler.Json(new { error = "no" }, HttpStatusCode.BadRequest);
        using var client = Client(handler);

        await Assert.ThrowsAsync<BadRequestException>(() =>
            client.GetDecisionAsync(BinaryRequest())
        );
    }

    [Fact]
    public async Task Cancellation_is_an_abort()
    {
        var handler = ScriptedHandler.Hang();
        using var client = Client(handler);
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        await Assert.ThrowsAsync<ApiUserAbortException>(() =>
            client.GetDecisionAsync(BinaryRequest(), cancellationToken: cts.Token)
        );
    }

    [Fact]
    public async Task AsIDecisionClient_does_not_dispose_the_inner_client()
    {
        var handler = ScriptedHandler.Json(NoulBody());
        var inner = TestClient.Create(handler);
        var decisions = inner.AsIDecisionClient();
        decisions.Dispose();

        var result = await inner.SystemOneAsync("s", ("q", Question.Noul("?")));
        Assert.Equal(0.5, result.GetNoul("q").Noul);
        inner.Dispose();
    }

    [Fact]
    public async Task Owned_client_dispose_rejects_later_calls()
    {
        var decisions = new TypeSafeDecisionClient(
            new TypeSafeClientOptions { ApiKey = "k", LogLevel = TypeSafeLogLevel.Off }
        );
        decisions.Dispose();
        decisions.Dispose();

        await Assert.ThrowsAsync<ObjectDisposedException>(() =>
            decisions.GetDecisionAsync(BinaryRequest())
        );
    }

    [Fact]
    public void GetService_returns_metadata_and_the_inner_client()
    {
        var handler = ScriptedHandler.Json(NoulBody());
        var inner = TestClient.Create(handler);
        using var decisions = new TypeSafeDecisionClient(inner, ownsClient: true);

        var metadata = Assert.IsType<DecisionClientMetadata>(
            decisions.GetService(typeof(DecisionClientMetadata))
        );
        Assert.Equal("TypeSafe", metadata.ProviderName);
        Assert.Equal(new Uri(TypeSafeClient.DefaultBaseUrl), metadata.ProviderUri);
        Assert.Equal(TypeSafeClient.DefaultModelName, metadata.DefaultModelId);
        Assert.Equal(
            [DecisionKind.Binary, DecisionKind.Choice, DecisionKind.Score],
            metadata.SupportedKinds
        );
        Assert.Same(inner, decisions.GetService(typeof(ITypeSafeClient)));
        Assert.Same(inner, decisions.GetService(typeof(TypeSafeClient)));
        Assert.Same(decisions, decisions.GetService(typeof(IDecisionClient)));
        Assert.Null(decisions.GetService(typeof(DecisionClientMetadata), "other"));
        ITypeSafeClient? missing = null;
        Assert.Throws<ArgumentNullException>(() => missing!.AsIDecisionClient());
        Assert.Throws<ArgumentNullException>(() =>
            new TypeSafeDecisionClient((ITypeSafeClient)null!)
        );
    }

    [Fact]
    public void AddTypeSafeDecisionClient_registers_a_decision_client()
    {
        var services = new ServiceCollection();
        services.AddTypeSafeDecisionClient(options =>
        {
            options.ApiKey = "di-key";
            options.BaseUrl = "https://di.test";
            options.LogLevel = TypeSafeLogLevel.Off;
        });

        using var provider = services.BuildServiceProvider();
        var decisions = provider.GetRequiredService<IDecisionClient>();
        var metadata = Assert.IsType<DecisionClientMetadata>(
            decisions.GetService(typeof(DecisionClientMetadata))
        );
        Assert.Equal("TypeSafe", metadata.ProviderName);
        Assert.Equal(new Uri("https://di.test"), metadata.ProviderUri);
        var inner = Assert.IsType<TypeSafeClient>(decisions.GetService(typeof(ITypeSafeClient)));
        Assert.Equal("https://di.test", inner.BaseUrl);
        Assert.Equal("https://di.test", provider.GetRequiredService<ITypeSafeClient>().BaseUrl);
    }

    private static TypeSafeDecisionClient Client(ScriptedHandler handler) =>
        new(TestClient.Create(handler), ownsClient: true);

    private static DecisionRequest BinaryRequest() =>
        new([new BinaryDecisionQuestion("q", "Yes?")])
        {
            State = JsonSerializer.SerializeToElement("hello"),
        };

    private static DecisionRequest ScoreRequest() =>
        new([
            new ScoreDecisionQuestion(
                "urgency",
                [new DecisionScoreLevel("low", "can wait"), new DecisionScoreLevel("high", "now")],
                "How urgent?"
            ),
        ])
        {
            State = JsonSerializer.SerializeToElement("ticket"),
        };

    private static object NoulBody() =>
        new
        {
            model = "m",
            answers = new { q = new { type = "noul", noul = 0.5 } },
            usage = new { input_tokens = 1, output_tokens = 1 },
        };

    private static JsonObject ChoiceAnswer(JsonElement question, string?[] selected)
    {
        var probabilities = new JsonObject();
        foreach (var option in question.GetProperty("criteria").EnumerateObject())
        {
            var chosen = option.Name.Contains("billing", StringComparison.OrdinalIgnoreCase);
            probabilities[option.Name] = chosen ? 1 : 0;
            if (chosen)
            {
                selected[0] = option.Name;
            }
        }

        selected[0] ??= question.GetProperty("criteria").EnumerateObject().First().Name;
        probabilities[selected[0]!] = 1;
        return new JsonObject
        {
            ["type"] = "choice",
            ["choice"] = selected[0],
            ["probabilities"] = probabilities,
        };
    }

    private static JsonObject ScoreAnswer(JsonElement question)
    {
        var count = question.GetProperty("criteria").GetArrayLength();
        var probabilities = new JsonObject();
        for (var index = 0; index < count; index++)
        {
            probabilities[index.ToString(System.Globalization.CultureInfo.InvariantCulture)] =
                index == count - 1 ? 1 : 0;
        }

        return new JsonObject
        {
            ["type"] = "score",
            ["score"] = count - 1,
            ["probabilities"] = probabilities,
        };
    }

    private sealed record SupportTicket(string Id, string Text);

    private sealed record TicketDecision(
        TicketCategory Category,
        double RefundProbability,
        double Urgency
    );

    private enum TicketCategory
    {
        Billing,
        Technical,
        Account,
    }
}
