using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using SpotifyTracker.Components.Stats;
using SpotifyTracker.Models;

namespace SpotifyTracker.Tests.Components;

public class TopListRenderTests
{
    private static readonly IReadOnlyList<TopItem> Items =
    [
        new TopItem { Id = "a", Name = "Alpha", Plays = 5, ListeningMs = 1000 },
        new TopItem { Id = "b", Name = "Beta", Plays = 10, ListeningMs = 1000 },
    ];

    private static async Task<string> RenderAsync(Dictionary<string, object?> parameters)
    {
        var services = new ServiceCollection().AddSingleton<ILoggerFactory>(NullLoggerFactory.Instance).BuildServiceProvider();
        await using var renderer = new HtmlRenderer(services, NullLoggerFactory.Instance);
        return await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var output = await renderer.RenderComponentAsync<TopList>(ParameterView.FromDictionary(parameters));
            return output.ToHtmlString();
        });
    }

    [Fact]
    public async Task Bars_scale_to_the_page_top_by_default()
    {
        var html = await RenderAsync(new() { ["Items"] = Items });
        Assert.Contains("width: 50%", html);
        Assert.Contains("width: 100%", html);
    }

    [Fact]
    public async Task Bars_scale_to_MaxPlays_when_given()
    {
        var html = await RenderAsync(new() { ["Items"] = Items, ["MaxPlays"] = (int?)40 });
        Assert.Contains("width: 12.5%", html);
        Assert.Contains("width: 25%", html);
        Assert.DoesNotContain("width: 100%", html);
    }

    [Fact]
    public async Task Title_is_omitted_when_empty_and_shown_when_given()
    {
        Assert.DoesNotContain("<h2", await RenderAsync(new() { ["Items"] = Items }));
        Assert.Contains("<h2 class=\"chart-title\">Top tracks</h2>", await RenderAsync(new() { ["Items"] = Items, ["Title"] = "Top tracks" }));
    }
}
