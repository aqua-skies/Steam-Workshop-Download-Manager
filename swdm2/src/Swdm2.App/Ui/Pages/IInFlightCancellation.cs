namespace Swdm2.App.Ui.Pages;

/// <summary>Cancels page-owned requests when their UI leaves the active navigation region.</summary>
public interface IInFlightCancellation
{
    void CancelInFlight();
}
