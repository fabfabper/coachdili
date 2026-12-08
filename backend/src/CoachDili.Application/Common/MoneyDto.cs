namespace CoachDili.Application.Common;

/// <summary>An amount in an ISO 4217 currency, serialized as <c>{ "amount": 120.00, "currency": "CHF" }</c>.</summary>
public sealed record MoneyDto(decimal Amount, string Currency);
