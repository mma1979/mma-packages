namespace Mma.Email;

public class SmtpService : IEmailService
{
    private readonly IFluentEmail _fluentEmail;

    public SmtpService(IFluentEmail fluentEmail)
    {
        _fluentEmail = fluentEmail;
    }

    public async Task<bool> Send(string to, string subject, string body, bool isHtml = true)
    {
        return await Policy
             .Handle<SocketException>()
             .Or<TimeoutException>()
             .Or<SmtpException>()
             .RetryAsync(3)
             .ExecuteAsync(async () =>
             {
                 var response = await SendTask(to, subject, body, isHtml);
                 return response.Successful;
             });

    }

    private async Task<SendResponse> SendTask(string to, string subject, string body, bool isHtml)
    {
        var response = await _fluentEmail
          .To(to)
          .Subject(subject)
          .Body(body, isHtml)
          .SendAsync();

        return response;
    }
}
