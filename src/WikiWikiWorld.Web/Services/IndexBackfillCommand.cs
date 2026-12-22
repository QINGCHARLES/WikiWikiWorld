using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace WikiWikiWorld.Web.Services;

/// <summary>
/// Runs explicit database maintenance without starting the website or creating a missing database.
/// </summary>
public static class IndexBackfillCommand
{
	/// <summary>
	/// Reports changes to the category or reference index by default, or commits them when the operator supplies --apply.
	/// </summary>
	/// <param name="Command"><c>backfill-categories</c> or <c>backfill-references</c>.</param>
	/// <param name="Arguments">An existing database path, optionally followed by --apply.</param>
	/// <returns>Zero on success, two for usage errors, one on failure, or 130 on cancellation.</returns>
	public static async Task<int> RunAsync(string Command, string[] Arguments)
	{
		if (Arguments.Length is < 1 or > 2 || (Arguments.Length == 2 && Arguments[1] != "--apply"))
		{
			Console.Error.WriteLine($"Usage: {Command} <database-path> [--apply]");
			return 2;
		}
		using CancellationTokenSource Cancellation = new();
		ConsoleCancelEventHandler CancelHandler = (_, Event) => { Event.Cancel = true; Cancellation.Cancel(); };
		Console.CancelKeyPress += CancelHandler;
		try
		{
			bool Apply = Arguments.Length == 2;
			string DatabasePath = Path.GetFullPath(Arguments[0]);
			Console.WriteLine($"{(Apply ? "Applying" : "Dry run")}: {DatabasePath}");
			SqliteConnectionStringBuilder ConnectionString = new()
			{
				DataSource = DatabasePath, Mode = Apply ? SqliteOpenMode.ReadWrite : SqliteOpenMode.ReadOnly,
				ForeignKeys = true, DefaultTimeout = 30
			};
			await using SqliteConnection Connection = new(ConnectionString.ToString());
			await Connection.OpenAsync(Cancellation.Token);
			await using WikiWikiWorldDbContext Context = new(new DbContextOptionsBuilder<WikiWikiWorldDbContext>()
				.UseSqlite(Connection).Options);
			// Trusted domains affect external-link rendering only, not what an article contains.
			MarkdownPipelineFactory Pipeline = new(new TrustedLinkDomainList());
			await (Command == "backfill-references"
				? new ArticleReferenceBackfill(Context, Pipeline).RunAsync(Apply, Console.Out, Cancellation.Token)
				: new CategoryMembershipBackfill(Context, Pipeline).RunAsync(Apply, Console.Out, Cancellation.Token));
			return 0;
		}
		catch (OperationCanceledException)
		{
			Console.Error.WriteLine("Cancelled. Completed batches remain committed; rerun to finish.");
			return 130;
		}
		catch (Exception Error)
		{
			Console.Error.WriteLine($"Backfill failed: {Error.Message}");
			return 1;
		}
		finally
		{
			Console.CancelKeyPress -= CancelHandler;
		}
	}
}
