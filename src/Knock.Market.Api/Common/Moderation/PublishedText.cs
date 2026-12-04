using Knock.Contracts.Moderation;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Knock.Market.Api.Common.Moderation;

/// <summary>Revisa de una sola vez los textos libres que otra persona podrá leer, antes de guardarlos. Falla cerrado.</summary>
internal static class PublishedText
{
    public static async Task EnsureAllowedAsync(this IContentModerator moderator, CancellationToken cancellationToken, params string?[] texts)
    {
        var joined = string.Join((char)10, texts.Where(text => !string.IsNullOrWhiteSpace(text)).Select(text => text!.Trim()));
        if (joined.Length == 0)
        {
            return;
        }

        var review = await moderator.ReviewTextAsync(joined, cancellationToken);
        if (review.Outcome != ModerationOutcome.Allowed)
        {
            throw new TextBlockedException(review.Outcome, review.RetryAfterSeconds);
        }
    }
}

/// <summary>Traduce <see cref="TextBlockedException"/> a ProblemDetails: 422 <c>content_rejected</c>, 429 <c>moderation_limit</c> o 503 <c>moderation_unavailable</c>.</summary>
[AttributeUsage(AttributeTargets.Class)]
internal sealed class TextModerationProblemsAttribute : ExceptionFilterAttribute
{
    public override void OnException(ExceptionContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (context.Exception is not TextBlockedException blocked)
        {
            return;
        }

        var (status, code) = blocked.Outcome switch
        {
            ModerationOutcome.Rejected => (StatusCodes.Status422UnprocessableEntity, "content_rejected"),
            ModerationOutcome.LimitReached => (StatusCodes.Status429TooManyRequests, "moderation_limit"),
            _ => (StatusCodes.Status503ServiceUnavailable, "moderation_unavailable"),
        };
        var factory = context.HttpContext.RequestServices.GetRequiredService<Microsoft.AspNetCore.Mvc.Infrastructure.ProblemDetailsFactory>();
        var problem = factory.CreateProblemDetails(context.HttpContext, status);
        problem.Extensions["code"] = code;
        if (blocked.RetryAfterSeconds is { } seconds)
        {
            context.HttpContext.Response.Headers.RetryAfter = seconds.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }

        context.Result = new ObjectResult(problem) { StatusCode = status, ContentTypes = { "application/problem+json" } };
        context.ExceptionHandled = true;
    }
}

/// <summary>Respaldo sin moderación registrada: falla cerrado.</summary>
internal sealed class UnavailableTextModerator : IContentModerator
{
    public Task<ModerationResult> ReviewTextAsync(string text, CancellationToken cancellationToken) =>
        Task.FromResult(new ModerationResult(ModerationOutcome.Unavailable));

    public Task<ModerationResult> ReviewImageAsync(ReadOnlyMemory<byte> image, CancellationToken cancellationToken) =>
        Task.FromResult(new ModerationResult(ModerationOutcome.Unavailable));
}
