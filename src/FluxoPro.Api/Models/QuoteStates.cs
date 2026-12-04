namespace FluxoPro.Api.Models;

public interface IQuoteState
{
    bool CanTransition(string next, bool pdfGenerated);
    bool CanRetry(bool pdfGenerated);
}

public static class QuoteStates
{
    public static IQuoteState ForStatus(string status) => status switch
    {
        QuoteStatus.Received => ReceivedState.Instance,
        QuoteStatus.Processing => ProcessingState.Instance,
        QuoteStatus.Completed => CompletedState.Instance,
        QuoteStatus.Failed => FailedState.Instance,
        _ => UnknownState.Instance
    };
}

public sealed class ReceivedState : IQuoteState
{
    public static readonly ReceivedState Instance = new();
    private ReceivedState() { }
    public bool CanTransition(string next, bool pdfGenerated) => next is QuoteStatus.Processing or QuoteStatus.Failed;
    public bool CanRetry(bool pdfGenerated) => false;
}

public sealed class ProcessingState : IQuoteState
{
    public static readonly ProcessingState Instance = new();
    private ProcessingState() { }
    public bool CanTransition(string next, bool pdfGenerated) => next == QuoteStatus.Failed || next == QuoteStatus.Completed && pdfGenerated;
    public bool CanRetry(bool pdfGenerated) => false;
}

public sealed class CompletedState : IQuoteState
{
    public static readonly CompletedState Instance = new();
    private CompletedState() { }
    public bool CanTransition(string next, bool pdfGenerated) => false;
    public bool CanRetry(bool pdfGenerated) => false;
}

public sealed class FailedState : IQuoteState
{
    public static readonly FailedState Instance = new();
    private FailedState() { }
    public bool CanTransition(string next, bool pdfGenerated) => false;
    public bool CanRetry(bool pdfGenerated) => !pdfGenerated;
}

public sealed class UnknownState : IQuoteState
{
    public static readonly UnknownState Instance = new();
    private UnknownState() { }
    public bool CanTransition(string next, bool pdfGenerated) => false;
    public bool CanRetry(bool pdfGenerated) => false;
}
