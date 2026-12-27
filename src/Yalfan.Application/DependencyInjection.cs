using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using Yalfan.Application.Assistant;
using Yalfan.Application.Common.Handlers;
using Yalfan.Application.Common.Sms;
using Yalfan.Application.Identity.Sessions;
using Yalfan.Application.Notifications;

namespace Yalfan.Application;

public static class DependencyInjection
{
    /// <summary>Registers the Application layer: use-case handlers, validators and their helpers.</summary>
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        // A rule stops at its first failure, so each field reports one problem: "required" and
        // "too short" for the same empty box is noise for the operator.
        ValidatorOptions.Global.DefaultRuleLevelCascadeMode = CascadeMode.Stop;

        services.AddScoped<SessionIssuer>();

        // The SMS queue (ADR 0054): a business message joins the caller's save; the background
        // worker in Infrastructure runs the rounds and sends the login codes through these.
        services.AddScoped<IOutgoingSms, OutgoingSms>();
        services.AddScoped<SmsQueueWork>();
        services.AddScoped<SendLoginCode>();

        // A contractor's messages on the events of his work and his money, queued by each use case
        // in its own save (task 10.5, ADR 0056).
        services.AddScoped<ContractorNotices>();

        // The day's late messages (task 10.5b, ADR 0057), run by a background worker in
        // Infrastructure, which also gives the summary's numbers from the settings.
        services.AddScoped<ILateNoticeRun, LateNoticeRun>();

        // The panel's assistant (task 3.11, ADR 0092): the model itself is Infrastructure's, which also
        // runs the forgetting once a day.
        services.AddScoped<HowToAssistant>();
        services.AddScoped<ForgetOldQuestions>();

        return services.AddUseCases(typeof(DependencyInjection).Assembly);
    }
}
