using System.Net;
using AwesomeAssertions;
using SSSKL.Mobile.Core.Api;
using SSSKL.Mobile.Presentation.ViewModels;

namespace SSSKL.Mobile.Test.Presentation.ViewModels;

[TestClass]
public sealed class PagedListViewModelFilterTests
{
    [TestMethod]
    public void LoadFailure_ExpectsApiAndConnectionErrors_NotBugs()
    {
        LoadFailure.IsExpected(new ApiException(HttpStatusCode.NotFound, "Resource not found", "feature_disabled")).Should().BeTrue();
        LoadFailure.IsExpected(new HttpRequestException("Connection refused")).Should().BeTrue();
        LoadFailure.IsExpected(new TaskCanceledException()).Should().BeTrue();
        LoadFailure.IsExpected(new System.Text.Json.JsonException()).Should().BeTrue();
        LoadFailure.IsExpected(new InvalidOperationException()).Should().BeFalse();
    }

    /// <summary>
    /// On iOS (CoreCLR, Debug) an exception filter in the generic base's shared code doesn't catch: every failed
    /// list load crashed the app. Unit tests run on the desktop JIT, where filters work, so guard the source.
    /// </summary>
    [TestMethod]
    public void PagedListViewModel_HasNoExceptionFilters()
    {
        var source = File.ReadAllText(FindSource());

        source.Should().NotMatchRegex(@"catch\s*\([^)]*\)\s*when");
    }

    private static string FindSource()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            var candidate = Path.Join(dir.FullName, "SSSKL.Mobile.Presentation", "ViewModels", "PagedListViewModel.cs");
            if (File.Exists(candidate))
            {
                return candidate;
            }
        }
        throw new FileNotFoundException("PagedListViewModel.cs not found above the test output");
    }
}
