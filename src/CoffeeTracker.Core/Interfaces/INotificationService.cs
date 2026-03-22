namespace CoffeeTracker.Core.Interfaces;

public interface INotificationService
{
    Task SendAlertAsync(string message);
}
