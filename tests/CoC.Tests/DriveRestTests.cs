using System.Net;
using System.Text;
using CoC.Online;

namespace CoC.Tests;

// what is sent to the Drive and what is made of its answers, with the network played by the test
public sealed class DriveRestTests
{
    private readonly Network _network = new();
    private string? _token = "held";

    private DriveRest Drive => new(new HttpClient(_network), () => _token);

    [Fact]
    public async Task A_file_is_made_in_one_call_with_its_name_and_content()
    {
        _network.Answer("""{"id":"abc","headRevisionId":"r1"}""");

        var stamp = await Drive.CreateAsync("gra.json", """{"x":1}""");

        Assert.Equal(new DriveStamp("abc", "r1"), stamp);
        var (method, url, authorization, body, type) = Assert.Single(_network.Sent);
        Assert.Equal(HttpMethod.Post, method);
        Assert.Equal(
            "https://www.googleapis.com/upload/drive/v3/files?uploadType=multipart&fields=id,headRevisionId", url);
        Assert.Equal("Bearer held", authorization);
        Assert.StartsWith("multipart/related", type);
        Assert.Contains("\"name\":\"gra.json\"", body);
        Assert.Contains("""{"x":1}""", body);
    }

    [Fact]
    public async Task Content_is_written_and_read_by_the_id_of_the_file()
    {
        _network.Answer("""{"headRevisionId":"r2"}""");
        _network.Answer("""{"headRevisionId":"r2"}""");
        _network.Answer("""{"x":2}""");

        Assert.Equal("r2", await Drive.WriteAsync("abc", """{"x":2}"""));
        Assert.Equal(("""{"x":2}""", "r2"), await Drive.ReadAsync("abc"));

        Assert.Equal(
            [
                (HttpMethod.Patch,
                    "https://www.googleapis.com/upload/drive/v3/files/abc?uploadType=media&fields=headRevisionId"),
                (HttpMethod.Get, "https://www.googleapis.com/drive/v3/files/abc?fields=headRevisionId"),
                (HttpMethod.Get, "https://www.googleapis.com/drive/v3/files/abc?alt=media"),
            ],
            _network.Sent.Select(sent => (sent.Method, sent.Url)));
    }

    [Fact]
    public async Task The_other_player_is_let_in_as_a_writer()
    {
        _network.Answer("""{"id":"p"}""");

        await Drive.ShareAsync("abc", "friend@example.com");

        var sent = Assert.Single(_network.Sent);
        Assert.Equal(
            "https://www.googleapis.com/drive/v3/files/abc/permissions?sendNotificationEmail=true", sent.Url);
        Assert.Contains("\"role\":\"writer\"", sent.Body);
        Assert.Contains("\"type\":\"user\"", sent.Body);
        Assert.Contains("\"emailAddress\":\"friend@example.com\"", sent.Body);
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized, "authError", DriveProblem.SignedOut)]
    [InlineData(HttpStatusCode.NotFound, "notFound", DriveProblem.NoAccess)]
    [InlineData(HttpStatusCode.Forbidden, "appNotAuthorizedToFile", DriveProblem.NoAccess)]
    [InlineData(HttpStatusCode.Forbidden, "insufficientFilePermissions", DriveProblem.Denied)]
    [InlineData(HttpStatusCode.Forbidden, "userRateLimitExceeded", DriveProblem.Busy)]
    [InlineData(HttpStatusCode.TooManyRequests, "", DriveProblem.Busy)]
    [InlineData(HttpStatusCode.ServiceUnavailable, "", DriveProblem.Busy)]
    [InlineData(HttpStatusCode.BadRequest, "invalid", DriveProblem.Refused)]
    public async Task A_refusal_is_told_apart(HttpStatusCode status, string reason, DriveProblem problem)
    {
        _network.Answer($$$"""{"error":{"message":"no","errors":[{"reason":"{{{reason}}}"}]}}""", status);

        var thrown = await Assert.ThrowsAsync<DriveException>(() => Drive.RevisionAsync("abc"));

        Assert.Equal(problem, thrown.Problem);
    }

    [Fact]
    public async Task No_network_and_no_token_are_said_as_such()
    {
        _network.Fails = true;
        var thrown = await Assert.ThrowsAsync<DriveException>(() => Drive.RevisionAsync("abc"));
        Assert.Equal(DriveProblem.Offline, thrown.Problem);

        _token = null;
        thrown = await Assert.ThrowsAsync<DriveException>(() => Drive.RevisionAsync("abc"));
        Assert.Equal(DriveProblem.SignedOut, thrown.Problem);
        Assert.Single(_network.Sent);
    }

    [Fact]
    public async Task An_answer_without_what_was_asked_for_is_refused()
    {
        _network.Answer("<html>");
        _network.Answer("{}");

        for (var i = 0; i < 2; i++)
        {
            var thrown = await Assert.ThrowsAsync<DriveException>(() => Drive.RevisionAsync("abc"));
            Assert.Equal(DriveProblem.Refused, thrown.Problem);
        }
    }

    private sealed class Network : HttpMessageHandler
    {
        private readonly Queue<(string Body, HttpStatusCode Status)> _answers = [];

        public List<(HttpMethod Method, string Url, string Authorization, string Body, string Type)> Sent { get; } = [];

        public bool Fails { get; set; }

        public void Answer(string body, HttpStatusCode status = HttpStatusCode.OK) => _answers.Enqueue((body, status));

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Sent.Add((
                request.Method, request.RequestUri!.ToString(), request.Headers.Authorization!.ToString(),
                request.Content is null ? "" : await request.Content.ReadAsStringAsync(cancellationToken),
                request.Content?.Headers.ContentType?.ToString() ?? ""));
            if (Fails)
            {
                throw new HttpRequestException("no network");
            }

            var (body, status) = _answers.Dequeue();
            return new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8) };
        }
    }
}
