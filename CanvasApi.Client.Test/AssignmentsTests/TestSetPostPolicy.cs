using System.Net;
using System.Net.Http;
using System.Threading;
using Microsoft.Extensions.DependencyInjection;
using Newtonsoft.Json.Linq;

namespace CanvasApi.Client.Test.AssignmentsTests;

/// <summary>SetPostPolicy against a canned Canvas response; no live Canvas.</summary>
public class TestSetPostPolicy
{
    private sealed class CannedHandler(HttpStatusCode status, string body) : HttpMessageHandler
    {
        public HttpRequestMessage Request { get; private set; }
        public string RequestBody { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            this.Request = request;
            this.RequestBody = await request.Content!.ReadAsStringAsync(cancellationToken);
            return new HttpResponseMessage(status) { Content = new StringContent(body) };
        }
    }

    private static (CanvasApiClient Client, CannedHandler Handler) Client(string body, HttpStatusCode status = HttpStatusCode.OK)
    {
        var handler = new CannedHandler(status, body);
        var http = new HttpClient(handler) { BaseAddress = new Uri("https://canvas.example.edu") };
        return (new CanvasApiClient(http, new ServiceCollection().BuildServiceProvider()), handler);
    }

    [Test]
    public async Task Sends_the_mutation_as_json_and_returns_the_new_policy()
    {
        var (client, handler) = Client("""{"data":{"setAssignmentPostPolicy":{"postPolicy":{"postManually":true},"errors":null}}}""");

        var result = await client.Assignments.SetPostPolicy(6831, true);

        Assert.That(result, Is.True);
        Assert.That(handler.Request.RequestUri!.AbsolutePath, Is.EqualTo("/api/graphql"));
        Assert.That(handler.Request.Content!.Headers.ContentType!.MediaType, Is.EqualTo("application/json"));
        var sent = JObject.Parse(handler.RequestBody);
        Assert.That(sent["query"]!.ToString(), Does.Contain("setAssignmentPostPolicy"));
        Assert.That(sent["variables"]!["id"]!.ToString(), Is.EqualTo("6831"));
        Assert.That(sent["variables"]!["postManually"]!.Value<bool>(), Is.True);
    }

    [Test]
    public void Mutation_errors_throw()
    {
        var (client, _) = Client("""{"data":{"setAssignmentPostPolicy":{"postPolicy":null,"errors":[{"message":"not allowed"}]}}}""");

        var ex = Assert.ThrowsAsync<InvalidOperationException>(() => client.Assignments.SetPostPolicy(1, false));
        Assert.That(ex!.Message, Does.Contain("not allowed"));
    }

    [Test]
    public void Top_level_graphql_errors_throw()
    {
        var (client, _) = Client("""{"errors":[{"message":"insufficient permissions"}]}""");

        var ex = Assert.ThrowsAsync<CanvasApiException>(() => client.Assignments.SetPostPolicy(1, false));
        Assert.That(ex!.Message, Does.Contain("insufficient permissions"));
    }

    [Test]
    public void Http_failure_throws()
    {
        var (client, _) = Client("""{"errors":[{"message":"unauthorized"}]}""", HttpStatusCode.Unauthorized);

        Assert.ThrowsAsync<CanvasApiException>(() => client.Assignments.SetPostPolicy(1, true));
    }
}
