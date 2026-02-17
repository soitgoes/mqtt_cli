using System.CommandLine;
using System.Security.Authentication;
using System.Text;
using MQTTnet;
using MQTTnet.Adapter;

namespace MqttCli;

static class Program
{
    static async Task<int> Main(string[] args)
    {
        var root = new RootCommand("MQTT CLI client for subscribing and publishing.");

        var hostOption = new Option<string>("--host", "Broker host") { IsRequired = true };
        var portOption = new Option<ushort>("--port", () => 1883, "Broker port");
        var userOption = new Option<string?>("--username", "Username");
        var passwordOption = new Option<string?>("--password", "Password");
        var ignoreCertOption = new Option<bool>("--ignore-cert", () => false, "Ignore TLS certificate validation");

        var subCmd = new Command("sub", "Subscribe to a topic");
        var topicOption = new Option<string>("--topic", "Topic to subscribe to") { IsRequired = true };
        subCmd.AddOption(hostOption);
        subCmd.AddOption(portOption);
        subCmd.AddOption(userOption);
        subCmd.AddOption(passwordOption);
        subCmd.AddOption(ignoreCertOption);
        subCmd.AddOption(topicOption);
        subCmd.SetHandler(RunSubAsync, hostOption, portOption, userOption, passwordOption, ignoreCertOption, topicOption);

        var pubCmd = new Command("pub", "Publish a message to a topic");
        var messageOption = new Option<string>("--message", "Message payload") { IsRequired = true };
        pubCmd.AddOption(hostOption);
        pubCmd.AddOption(portOption);
        pubCmd.AddOption(userOption);
        pubCmd.AddOption(passwordOption);
        pubCmd.AddOption(ignoreCertOption);
        pubCmd.AddOption(topicOption);
        pubCmd.AddOption(messageOption);
        pubCmd.SetHandler(RunPubAsync, hostOption, portOption, userOption, passwordOption, ignoreCertOption, topicOption, messageOption);

        root.AddCommand(subCmd);
        root.AddCommand(pubCmd);

        return await root.InvokeAsync(args);
    }

    static MqttClientOptions BuildOptions(string host, ushort port, string? username, string? password, bool ignoreCert)
    {
        var builder = new MqttClientOptionsBuilder()
            .WithClientId($"mqtt-cli-{Guid.NewGuid():N}")
            .WithTcpServer(host, port);

        if (!string.IsNullOrEmpty(username))
            builder = builder.WithCredentials(username, password ?? "");

        if (ignoreCert)
        {
            builder = builder.WithTlsOptions(o =>
                o.WithCertificateValidationHandler(_ => true));
        }

        return builder.Build();
    }

    static bool IsCertificateOrTlsError(Exception ex)
    {
        if (ex is AuthenticationException)
            return true;
        var msg = (ex.Message + " " + (ex.InnerException?.Message ?? "")).ToLowerInvariant();
        return msg.Contains("certificate") || msg.Contains("ssl") || msg.Contains("tls") ||
               msg.Contains("authentication") || msg.Contains("expected at least") ||
               msg.Contains("bytes but there are only");
    }

    static void WriteConnectionError(Exception ex, bool ignoreCert)
    {
        if (IsCertificateOrTlsError(ex) && !ignoreCert)
        {
            Console.Error.WriteLine("Connection failed: TLS certificate validation failed.");
            Console.Error.WriteLine("The broker's certificate could not be verified (e.g. self-signed or hostname mismatch).");
            Console.Error.WriteLine();
            Console.Error.WriteLine("To connect anyway for development or testing, use: --ignore-cert");
        }
        else
        {
            Console.Error.WriteLine($"Connection failed: {ex.Message}");
            for (var inner = ex.InnerException; inner != null; inner = inner.InnerException)
                Console.Error.WriteLine($"  {inner.Message}");
        }
    }

    static async Task<MqttClientConnectResult?> TryConnectAsync(IMqttClient client, MqttClientOptions options, bool ignoreCert)
    {
        try
        {
            return await client.ConnectAsync(options, CancellationToken.None);
        }
        catch (MqttConnectingFailedException ex)
        {
            WriteConnectionError(ex, ignoreCert);
            return null;
        }
        catch (AuthenticationException ex)
        {
            WriteConnectionError(ex, ignoreCert);
            return null;
        }
        catch (Exception ex) when (IsCertificateOrTlsError(ex))
        {
            WriteConnectionError(ex, ignoreCert);
            return null;
        }
    }

    static async Task RunSubAsync(string host, ushort port, string? username, string? password, bool ignoreCert, string topic)
    {
        var options = BuildOptions(host, port, username, password, ignoreCert);
        var factory = new MqttClientFactory();
        using var client = factory.CreateMqttClient();

        client.ApplicationMessageReceivedAsync += e =>
        {
            var payload = e.ApplicationMessage.Payload is { Length: > 0 } bytes
                ? Encoding.UTF8.GetString(bytes)
                : "(empty)";
            Console.WriteLine($"{e.ApplicationMessage.Topic}: {payload}");
            return Task.CompletedTask;
        };

        var result = await TryConnectAsync(client, options, ignoreCert);
        if (result is null || (int)result.ResultCode != 0) // 0 = Success (MqttConnectReasonCode)
        {
            if (result is not null)
                Console.Error.WriteLine($"Connect failed: {result.ResultCode}");
            return;
        }

        var subOptions = new MqttClientSubscribeOptionsBuilder()
            .WithTopicFilter(f => f.WithTopic(topic).WithAtMostOnceQoS())
            .Build();

        MqttClientSubscribeResult subResult;
        try
        {
            subResult = await client.SubscribeAsync(subOptions, CancellationToken.None);
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"Subscribe failed (no SUBACK or error): {ex.Message}");
            return;
        }

        foreach (var item in subResult.Items)
        {
            var code = (int)item.ResultCode;
            if (code > 2) // 0=QoS0, 1=QoS1, 2=QoS2 granted; 128+ = errors
            {
                Console.Error.WriteLine($"Subscribe failed for topic '{item.TopicFilter}': {item.ResultCode} (code {code})");
                return;
            }
        }

        Console.WriteLine($"Subscribed to {topic}. Press Ctrl+C to exit.");
        await Task.Delay(Timeout.Infinite);
    }

    static async Task RunPubAsync(string host, ushort port, string? username, string? password, bool ignoreCert, string topic, string message)
    {
        var options = BuildOptions(host, port, username, password, ignoreCert);
        var factory = new MqttClientFactory();
        using var client = factory.CreateMqttClient();

        var result = await TryConnectAsync(client, options, ignoreCert);
        if (result is null || (int)result.ResultCode != 0) // 0 = Success (MqttConnectReasonCode)
        {
            if (result is not null)
                Console.Error.WriteLine($"Connect failed: {result.ResultCode}");
            return;
        }

        var msg = new MqttApplicationMessageBuilder()
            .WithTopic(topic)
            .WithPayload(Encoding.UTF8.GetBytes(message))
            .Build();

        try
        {
            var pubResult = await client.PublishAsync(msg, CancellationToken.None);
            if (!pubResult.IsSuccess)
            {
                Console.Error.WriteLine($"Publish failed: {pubResult.ReasonCode}");
                if (!string.IsNullOrEmpty(pubResult.ReasonString))
                    Console.Error.WriteLine($"  {pubResult.ReasonString}");
                return;
            }
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"Publish failed: {ex.Message}");
            if (ex.InnerException != null)
                Console.Error.WriteLine($"  {ex.InnerException.Message}");
            return;
        }

        Console.WriteLine($"Published to {topic}.");
        await client.DisconnectAsync();
    }
}
