
namespace Mma.Sms;

public interface ISmsService
{
    Task Send(string to, string message);
}
