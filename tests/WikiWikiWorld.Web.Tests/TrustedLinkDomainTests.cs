using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using WikiWikiWorld.Data;
using WikiWikiWorld.Data.Models;
using WikiWikiWorld.Web.Helpers;
using WikiWikiWorld.Web.Services;
using Xunit;

namespace WikiWikiWorld.Web.Tests;

/// <summary>Verifies that the GOV.UK portal can be approved without trusting the whole government namespace.</summary>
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
}
