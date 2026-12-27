using Swdm2.App.Community;
using Xunit;

namespace Swdm2.UiTests.Tests.Community;

public sealed class CommunityCommentParserTests
{
    [WpfFact]
    public void Nested_Comment_Body_Excludes_Styles_And_Sibling_Metadata()
    {
        var html = """
            <div class="commentthread_comment extra" id="comment_123">
              <a class="commentthread_author_link"><bdi>Alice &amp; Bob</bdi></a>
              <span data-timestamp="1735689600">Yesterday</span>
              <div class="commentthread_comment_text">First<div>Nested <b>body</b></div><p>Last &lt;line&gt;</p>
                <style>.body { color: red; }</style><script>bad()</script><span hidden>Hidden</span></div>
              <div class="actions">Reply Delete</div>
            </div>
            <div class="commentthread_comment" id="comment_124">
              <a class="commentthread_author_link">Second author</a><span data-timestamp="9999999999999999">Bad date</span>
            </div>
            """;

        var comments = CommunityCommentParser.ParseComments(html);
        Assert.Equal(2, comments.Count);
        Assert.Equal("Alice & Bob", comments[0].Author);
        Assert.NotNull(comments[0].Time);
        Assert.Equal("First\nNested body\nLast <line>", comments[0].Content);
        Assert.Equal(string.Empty, comments[1].Content);
        Assert.Null(comments[1].Time);
    }

    [WpfFact]
    public void Comments_Are_Deduplicated_And_Limited_Without_Crossing_Containers()
    {
        var html = """
            <div id="comment_1" class="commentthread_comment"><div class="commentthread_comment_text">One</div></div>
            <div id="comment_1" class="commentthread_comment"><div class="commentthread_comment_text">Duplicate</div></div>
            <div id="comment_bad" class="commentthread_comment"><div class="commentthread_comment_text">Invalid</div></div>
            <div id="comment_2" class="commentthread_comment"><div class="commentthread_comment_text">Two</div></div>
            """;
        Assert.Equal(new[] { "One", "Two" }, CommunityCommentParser.ParseComments(html).Select(c => c.Content));
        Assert.Single(CommunityCommentParser.ParseComments(html, 1));
        Assert.Empty(CommunityCommentParser.ParseComments(html, 0));
    }
}
