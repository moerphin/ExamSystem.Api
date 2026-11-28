using System.Net;

namespace ExamSystem.Tests;

/// <summary>A hordozható exe a binárisba ágyazott frontendet szolgálja ki.</summary>
public class EmbeddedFrontendTests : ApiTestBase
{
    [Theory]
    [InlineData("/", "text/html")]
    [InlineData("/index.html", "text/html")]
    [InlineData("/student/exam.html", "text/html")]
    [InlineData("/js/api.js", "javascript")]
    [InlineData("/lib/bootstrap/bootstrap.min.css", "text/css")]
    public async Task Frontend_files_are_served_from_the_binary(string path, string contentType)
    {
        var response = await Anonymous().GetAsync(path);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains(contentType, response.Content.Headers.ContentType?.MediaType ?? "");
    }

    [Fact]
    public async Task Config_points_frontend_to_same_origin_api()
    {
        var body = await Anonymous().GetStringAsync("/js/config.js");
        Assert.Contains("'/api'", body);
    }

    [Fact]
    public async Task Readme_is_not_embedded()
    {
        Assert.Equal(HttpStatusCode.NotFound, (await Anonymous().GetAsync("/README.md")).StatusCode);
    }
}
