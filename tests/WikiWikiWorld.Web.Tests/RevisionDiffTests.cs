using WikiWikiWorld.Data.Models;
using WikiWikiWorld.Web.Services;
using Xunit;

namespace WikiWikiWorld.Web.Tests;

/// <summary>Exercises revision alignment, display limits and source fidelity.</summary>
public sealed class RevisionDiffTests
{
	/// <summary>A date correction isolates the changed word and preserves its heading.</summary>
	[Fact]
	public void SmallCorrection()
	{
		RevisionDiff Diff = RevisionDiff.Compare(Page("## Launch\n\nPublished in March 1984."), Page("## Launch\n\nPublished in April 1984."));
		Assert.Equal(DiffLayout.Inline, Diff.Layout);
		Assert.Equal((1, 1), (Diff.Added, Diff.Removed));
		DiffPassage Edit = Assert.Single(Diff.Passages);
		Assert.Equal("Launch", Edit.Section);
		Assert.Equal("March", Edit.Runs.Single(r => r.Change < 0).Text);
		Assert.Equal("April", Edit.Runs.Single(r => r.Change > 0).Text);
	}

	/// <summary>Spaces between replacement words do not break a phrase into alternating edits.</summary>
	[Fact]
	public void PhraseReplacement()
	{
		DiffPassage Edit = Assert.Single(RevisionDiff.Compare(Page("The overnight train."), Page("The Caledonian Sleeper.")).Passages);
		Assert.Equal("overnight train", Edit.Runs.Single(r => r.Change < 0).Text);
		Assert.Equal("Caledonian Sleeper", Edit.Runs.Single(r => r.Change > 0).Text);
	}

	/// <summary>Matching blank-line paragraphs keeps distant edits separate even after an insertion.</summary>
	[Fact]
	public void InsertionAndCorrection()
	{
		RevisionDiff Diff = RevisionDiff.Compare(Page("First\n\nLast"), Page("New\n\nFirst\n\nRevised"));
		Assert.Equal(DiffLayout.Grouped, Diff.Layout);
		Assert.Equal(2, Diff.Passages.Count);
		Assert.Equal(1, Diff.Passages[1].Gap);
		Assert.Equal("First", Diff.Passages[1].Previous);
		Assert.Equal(1, Diff.Removed);
	}

	/// <summary>Only one short edit may open inline and more than five require a separate page.</summary>
	/// <param name="Count">Changed paragraphs separated by unchanged paragraphs.</param>
	/// <param name="Layout">Expected scope.</param>
	[Theory]
	[InlineData(1, DiffLayout.Inline)]
	[InlineData(5, DiffLayout.Grouped)]
	[InlineData(6, DiffLayout.Full)]
	[InlineData(10, DiffLayout.Full)]
	public void DistributedEdits(int Count, DiffLayout Layout)
	{
		string Old = string.Join("\n\n", Enumerable.Range(1, Count).Select(i => $"## Part {i}\n\nIssue {i} old\n\nNote {i}"));
		RevisionDiff Diff = RevisionDiff.Compare(Page(Old), Page(Old.Replace("old", "new", StringComparison.Ordinal)));
		Assert.Equal(Count, Diff.Passages.Count);
		Assert.Equal(Layout, Diff.Layout);
	}

	/// <summary>Changes hidden by Markdown rendering still expose the original markup.</summary>
	[Fact]
	public void FormattingAndLongParagraphs()
	{
		Assert.True(Assert.Single(RevisionDiff.Compare(Page("**Bold**"), Page("Bold")).Passages).Source);
		Assert.Empty(RevisionDiff.Compare(Page("Same"), Page("Same")).Passages);
		Assert.Equal(DiffLayout.Grouped, RevisionDiff.Compare(Page(new string('a', 400)), Page("B")).Layout);
		Assert.Equal(DiffLayout.Full, RevisionDiff.Compare(Page("{{CoverGrid old}}"), Page("{{CoverGrid new}}")).Layout);
	}

	/// <summary>Reading view excludes the final category newline from pagination while source retains the deletion.</summary>
	[Fact]
	public void CategoryNewlineDoesNotCreateAFourthReadingPassage()
	{
		const string Text = "Old intro\n\n## History\n\nOld history\n\n## Press\n\nOld press\n\n## External links\n\n{{Categories}}";
		ArticleRevision Before = Page(Text + "\n");
		ArticleRevision After = Page(Text.Replace("Old", "New", StringComparison.Ordinal));
		Assert.Equal(3, RevisionDiff.Compare(Before, After).Passages.Count);
		RevisionDiff Source = RevisionDiff.Compare(Before, After, true);
		Assert.Equal(4, Source.Passages.Count);
		Assert.Equal("\n", Assert.Single(Source.Passages[^1].Runs, r => r.Change < 0).Text);
	}

	/// <summary>Trailing whitespace remains recoverable even when it is the entire edit.</summary>
	/// <param name="Suffix">Characters submitted at the end of the revision.</param>
	/// <param name="StoredSuffix">Characters retained after the article model normalizes line endings.</param>
	[Theory]
	[InlineData(" \t", " \t")]
	[InlineData("\r\n", "\n")]
	[InlineData("\n\n\n", "\n\n\n")]
	public void TrailingWhitespaceIsSourceOnly(string Suffix, string StoredSuffix)
	{
		ArticleRevision Before = Page("Same");
		ArticleRevision After = Page("Same" + Suffix);
		Assert.Empty(RevisionDiff.Compare(Before, After).Passages);
		DiffPassage Edit = Assert.Single(RevisionDiff.Compare(Before, After, true).Passages);
		Assert.Equal(StoredSuffix, Assert.Single(Edit.Runs, r => r.Change > 0).Text);
	}

	/// <summary>Both sides can be reconstructed exactly from source runs including Unicode and whitespace.</summary>
	[Fact]
	public void RoundTrip()
	{
		const string A = "The **first** issue  風景 😀 <tag>";
		const string B = "The *last* issue  夜景 ⭐ & more";
		DiffPassage Passage = Assert.Single(RevisionDiff.Compare(Page(A), Page(B), true).Passages);
		Assert.Equal(A, string.Concat(Passage.Runs.Where(r => r.Change <= 0).Select(r => r.Text)));
		Assert.Equal(B, string.Concat(Passage.Runs.Where(r => r.Change >= 0).Select(r => r.Text)));
	}

	/// <summary>Creates an article snapshot without persistent data.</summary>
	/// <param name="Text">The Markdown under test.</param>
	/// <returns>A revision with stable metadata.</returns>
	private static ArticleRevision Page(string Text) => new()
	{
		Text = Text, Culture = "en", Title = "Meridian", UrlSlug = "meridian", RevisionReason = ""
	};
}
