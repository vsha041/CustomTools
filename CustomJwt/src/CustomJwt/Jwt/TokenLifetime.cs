using System.Text.Json;

namespace CustomJwt.Jwt;

public enum LifetimeStatus { Active, NoExpiry, NotYetValid, Expired, InvalidDate }

/// <summary>Whether the token's own dates allow it to be used now. This says nothing about its signature.</summary>
public sealed record TokenLifetime(LifetimeStatus Status, string Message)
{
    public static TokenLifetime Evaluate(JsonElement payload, DateTimeOffset now)
    {
        DateTimeOffset? expires = null, notBefore = null;

        if (payload.TryGetProperty("exp", out var exp))
        {
            if (!Claims.TryReadDate(exp, out var date))
            {
                return new(LifetimeStatus.InvalidDate, "The expiry (exp) is not a valid date in seconds.");
            }

            expires = date;
        }

        if (payload.TryGetProperty("nbf", out var nbf))
        {
            if (!Claims.TryReadDate(nbf, out var date))
            {
                return new(LifetimeStatus.InvalidDate, "The \"not before\" date (nbf) is not a valid date in seconds.");
            }

            notBefore = date;
        }

        if (now >= expires)
        {
            return new(LifetimeStatus.Expired, $"Expired {Describe(now - expires.Value)} ago.");
        }

        if (now < notBefore)
        {
            return new(LifetimeStatus.NotYetValid, $"Not valid yet: starts in {Describe(notBefore.Value - now)}.");
        }

        return expires is null
            ? new(LifetimeStatus.NoExpiry, "No expiry date (exp) in the token.")
            : new(LifetimeStatus.Active, $"Not expired: {Describe(expires.Value - now)} left.");
    }

    private static string Describe(TimeSpan span)
    {
        static string Unit(long count, string name) => count == 1 ? $"1 {name}" : $"{count} {name}s";

        return span switch
        {
            { TotalDays: >= 1 } => span.Hours == 0 || span.Days >= 7
                ? Unit(span.Days, "day")
                : $"{Unit(span.Days, "day")} {Unit(span.Hours, "hour")}",
            { TotalHours: >= 1 } => $"{Unit(span.Hours, "hour")} {Unit(span.Minutes, "minute")}",
            { TotalMinutes: >= 1 } => $"{Unit(span.Minutes, "minute")} {Unit(span.Seconds, "second")}",
            _ => Unit(span.Seconds, "second"),
        };
    }
}
