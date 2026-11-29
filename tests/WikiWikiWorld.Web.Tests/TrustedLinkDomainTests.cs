using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using WikiWikiWorld.Data;
using WikiWikiWorld.Data.Models;
using WikiWikiWorld.Web.Helpers;
using WikiWikiWorld.Web.Services;
using Xunit;

namespace WikiWikiWorld.Web.Tests;

/// <summary>Verifies trusted-domain normalization and review decisions against SQLite.</summary>
public sealed class TrustedLinkDomainTests
{
	/// <summary>Preserves the GOV.UK portal's host and ordinary normalization for other sites.</summary>
	/// <param name="Input">The address proposed by a member.</param>
	/// <param name="Expected">The host that would be stored.</param>
	[Theory]
	[InlineData("https://WWW.GOV.UK./government", "www.gov.uk")]
	[InlineData("https://www.example.gov.uk/", "example.gov.uk")]
	[InlineData("https://www.example.com/page", "example.com")]
	public void NormalizeDomainPreservesGovUkPortal(string Input, string Expected)
	{
		TrustedDomainOutcome Outcome = TrustedLinkDomainService.NormalizeDomain(Input);
		Assert.Equal(Expected, (Outcome.Value as TrustedDomainChanged)?.Domain);
	}

	/// <summary>Refuses new proposals for the namespace and keeps legacy rows out of single and bulk confirmations.</summary>
	[Fact]
	public async Task SharedGovUkNamespaceCannotBecomeTrusted()
	{
		await using SqliteConnection Connection = new("Data Source=:memory:;Foreign Keys=True");
		await Connection.OpenAsync();
		await using WikiWikiWorldDbContext Context = new(new DbContextOptionsBuilder<WikiWikiWorldDbContext>().UseSqlite(Connection).Options);
		await Context.Database.EnsureCreatedAsync();
		Guid UserId = Guid.NewGuid();
		Context.Users.Add(new User { Id = UserId, UserName = "reviewer", DateCreated = DateTimeOffset.UtcNow });
		TrustedLinkDomain LegacyProposal = new() { Domain = "gov.uk", ProposalNote = "Legacy proposal", DateProposed = DateTimeOffset.UtcNow };
		Context.TrustedLinkDomains.Add(LegacyProposal);
		await Context.SaveChangesAsync();

		TrustedLinkDomainList LiveList = new();
		TrustedLinkDomainService Service = new(Context, LiveList);
		TrustedDomainRefused Refusal = Assert.IsType<TrustedDomainRefused>(
			(await Service.ProposeAsync("https://GOV.UK./government", "Proposal", UserId, default)).Value);
		Assert.False(Refusal.IsDuplicate);
		TrustedDomainRefused Confirmation = Assert.IsType<TrustedDomainRefused>(
			(await Service.ConfirmAsync(LegacyProposal.Id, UserId, null, default)).Value);
		Assert.Equal(Refusal.Message, Confirmation.Message);

		Assert.IsType<TrustedDomainChanged>((await Service.ProposeAsync("https://www.gov.uk/", "Official portal", UserId, default)).Value);
		int PortalId = await Context.TrustedLinkDomains.Where(Row => Row.Domain == "www.gov.uk").Select(Row => Row.Id).SingleAsync();
		Assert.Equal(1, await Service.ConfirmManyAsync([LegacyProposal.Id, PortalId], UserId, default));
		Assert.Equal(TrustedLinkDomainStatus.Pending, await Context.TrustedLinkDomains.Where(Row => Row.Id == LegacyProposal.Id)
			.Select(Row => Row.Status).SingleAsync());
		Assert.True(LinkDomainHelper.IsApprovedDomain("https://www.gov.uk/government", LiveList));
		Assert.False(LinkDomainHelper.IsApprovedDomain("https://example.gov.uk/", LiveList));
		Assert.IsType<TrustedDomainChanged>((await Service.DenyAsync(LegacyProposal.Id, UserId, "Shared namespace", default)).Value);
	}

	/// <summary>Checks that bulk denial records the reviewer once and leaves unchecked and already-decided proposals intact.</summary>
	[Fact]
	public async Task BulkDenialOnlyChangesSelectedPendingProposals()
	{
		await using SqliteConnection Connection = new("Data Source=:memory:;Foreign Keys=True");
		await Connection.OpenAsync();
		await using WikiWikiWorldDbContext Context = new(new DbContextOptionsBuilder<WikiWikiWorldDbContext>().UseSqlite(Connection).Options);
		await Context.Database.EnsureCreatedAsync();
		Guid ReviewerId = Guid.NewGuid();
		DateTimeOffset Now = DateTimeOffset.UtcNow;
		Context.Users.Add(new User { Id = ReviewerId, UserName = "reviewer", DateCreated = Now });
		TrustedLinkDomain First = new() { Domain = "first.example", ProposalNote = "First reason", DateProposed = Now };
		TrustedLinkDomain Second = new() { Domain = "second.example", ProposalNote = "Second reason", DateProposed = Now };
		TrustedLinkDomain Unchecked = new() { Domain = "unchecked.example", ProposalNote = "Leave in the queue", DateProposed = Now };
		TrustedLinkDomain Trusted = new()
		{
			Domain = "trusted.example", ProposalNote = "Previously approved", DateProposed = Now,
			Status = TrustedLinkDomainStatus.Trusted, DateReviewed = Now, ReviewNote = "Existing review"
		};
		Context.TrustedLinkDomains.AddRange(First, Second, Unchecked, Trusted);
		await Context.SaveChangesAsync();

		TrustedLinkDomainList LiveList = TrustedLinkDomainList.From([Trusted.Domain]);
		TrustedLinkDomainService Service = new(Context, LiveList);
		int[] Ids = [First.Id, Second.Id, Trusted.Id];
		Assert.Equal(2, await Service.DenyManyAsync(Ids, ReviewerId, default));
		Assert.Equal(0, await Service.DenyManyAsync(Ids, ReviewerId, default));

		Dictionary<int, TrustedLinkDomain> Rows = await Context.TrustedLinkDomains.AsNoTracking().ToDictionaryAsync(Row => Row.Id);
		foreach (TrustedLinkDomain Selected in new[] { First, Second })
		{
			TrustedLinkDomain Denied = Rows[Selected.Id];
			Assert.Equal(TrustedLinkDomainStatus.Denied, Denied.Status);
			Assert.Equal(ReviewerId, Denied.ReviewedByUserId);
			Assert.NotNull(Denied.DateReviewed);
			Assert.Equal(Selected.ProposalNote, Denied.ProposalNote);
			Assert.Null(Denied.ReviewNote);
		}
		Assert.Equal(TrustedLinkDomainStatus.Pending, Rows[Unchecked.Id].Status);
		Assert.Equal(TrustedLinkDomainStatus.Trusted, Rows[Trusted.Id].Status);
		Assert.Equal(Trusted.ReviewNote, Rows[Trusted.Id].ReviewNote);
		Assert.Equal(Trusted.Domain, Assert.Single(LiveList));
	}
}
