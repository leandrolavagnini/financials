namespace Financials.Application.Ai;

public sealed class AiNotConfiguredException() : Exception("The group has no usable AI configuration.");

public interface IAiGateway
{
    Task<bool> IsConfiguredAsync(CancellationToken cancellationToken);

    Task<string> CompleteAsync(AiPrompt prompt, CancellationToken cancellationToken);
}
