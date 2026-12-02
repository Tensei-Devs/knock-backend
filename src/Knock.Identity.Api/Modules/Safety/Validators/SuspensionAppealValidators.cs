using FluentValidation;
using Knock.Identity.Api.Modules.Safety.Domain;
using Knock.Identity.Api.Modules.Safety.Dtos;

namespace Knock.Identity.Api.Modules.Safety.Validators;

/// <summary>Formato del cuerpo de <c>POST /suspension/apelacion</c> (spec 060, R-03). Un valor inválido responde 422 con <c>errors.texto</c> y nunca lo repite.</summary>
internal sealed class SuspensionAppealBodyValidator : AbstractValidator<SuspensionAppealBody>
{
    public const string RequiredReason = "Required.";
    public const string FormatReason = "The value is not valid.";

    public SuspensionAppealBodyValidator() =>
        RuleFor(x => x.Texto).Cascade(CascadeMode.Stop)
            .NotEmpty().WithMessage(RequiredReason)
            .Must(ReportRules.IsValidText).WithMessage(FormatReason);
}

/// <summary>Formato del cuerpo de <c>POST /admin/apelaciones/{id}/resolucion</c> (spec 060, §5): <c>decision</c> es <c>aceptar</c> o <c>rechazar</c>.</summary>
internal sealed class AppealResolutionBodyValidator : AbstractValidator<AppealResolutionBody>
{
    public const string RequiredReason = "Required.";
    public const string FormatReason = "The value is not valid.";

    public AppealResolutionBodyValidator() =>
        RuleFor(x => x.Decision).Cascade(CascadeMode.Stop)
            .NotEmpty().WithMessage(RequiredReason)
            .Must(AppealDecisions.IsKnown).WithMessage(FormatReason);
}

/// <summary>Formato de <c>GET /admin/apelaciones</c> (spec 060, APE-01): <c>estado</c> pendiente, aceptada o rechazada y <c>limite</c> de 1 a 50. Un valor inválido responde 422 con <c>errors.&lt;campo&gt;</c> sin repetirlo.</summary>
internal sealed class AppealQueueQueryValidator : AbstractValidator<AppealQueueQuery>
{
    public const string FormatReason = "The value is not valid.";

    public AppealQueueQueryValidator()
    {
        RuleFor(x => x.Estado).Must(value => value is AppealStates.Pending or AppealStates.Accepted or AppealStates.Rejected).WithMessage(FormatReason).When(x => x.Estado is not null);
        RuleFor(x => x.Limite).InclusiveBetween(1, AppealQueueQuery.MaxLimit).WithMessage(FormatReason);
    }
}
