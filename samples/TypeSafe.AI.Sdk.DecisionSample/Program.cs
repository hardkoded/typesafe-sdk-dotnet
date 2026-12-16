// Copyright (c) Dario Kondratiuk.
// Licensed under the MIT License.

using System.ComponentModel;
using Microsoft.Extensions.AI;
using TypeSafe.AI.Sdk;

if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(Env.ApiKey)))
{
    Console.Error.WriteLine($"Set {Env.ApiKey} and re-run. Example:");
    Console.Error.WriteLine($"  export {Env.ApiKey}=tsk_...");
    Console.Error.WriteLine("  dotnet run --project samples/TypeSafe.AI.Sdk.DecisionSample");
    return 1;
}

using var typesafe = new TypeSafeClient();
using IDecisionClient client = typesafe.AsIDecisionClient();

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
            new("low", "Can wait for normal processing."),
            new("medium", "Should be handled today."),
            new("high", "Needs immediate attention."),
        ]
    );
});

var ticket = new SupportTicket(
    "T-1001",
    "I cannot sign in after resetting my password, and my team is blocked."
);

DecisionResponse<TicketDecision> response = await client.GetDecisionAsync(ticket, definition);
TicketDecision decision = response.Result;

Console.WriteLine($"Category: {decision.Category}");
foreach (var (category, probability) in response.GetChoiceDistribution(result => result.Category))
{
    Console.WriteLine($"  {category, -10} {probability:P1}");
}

Console.WriteLine($"Refund probability: {decision.RefundProbability:P1}");
Console.WriteLine($"Expected urgency (0=low, 2=high): {decision.Urgency:F2}");
Console.WriteLine(
    $"Tokens: {response.Usage?.InputTokenCount} in, {response.Usage?.OutputTokenCount} out"
);
Console.WriteLine($"Model: {response.ModelId}");
return 0;

internal sealed record SupportTicket(string Id, string Text);

internal sealed record TicketDecision(
    [property: Description("Classify the customer's main concern.")] TicketCategory Category,
    double RefundProbability,
    double Urgency
);

internal enum TicketCategory
{
    [Description("Payment, invoice, or charge concerns.")]
    Billing,

    [Description("Product defects, errors, or outages.")]
    Technical,

    [Description("Sign-in, profile, or account access.")]
    Account,
}
