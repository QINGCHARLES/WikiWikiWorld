using System.Diagnostics;
using System.Text;
using WikiWikiWorld.Web;

/// <summary>Replays the same raw documents through the installed formatter and the benchmark-only tokenizer.</summary>
internal static class Program
{
	/// <summary>Runs the existing middleware's document transformation and response encoding.</summary>
	/// <param name="Html">Unformatted Razor output.</param>
	/// <returns>UTF-8 response bytes.</returns>
	private static ReadOnlyMemory<byte> Baseline(string Html) =>
		Encoding.UTF8.GetBytes(HtmlPrettifyMiddleware.PrettifyHtmlAsync(Html, default).GetAwaiter().GetResult());

	/// <summary>Includes the cost of discarding unsupported input and reformatting it through the DOM.</summary>
	/// <param name="Html">Unformatted Razor output.</param>
	/// <returns>UTF-8 bytes as selected by the middleware.</returns>
	private static ReadOnlyMemory<byte> Candidate(string Html) =>
		TokenFormatter.TryFormat(Html, default, out ReadOnlyMemory<byte> Result) ? Result : Baseline(Html);

	/// <summary>Measures process allocations including any parser continuations on worker threads.</summary>
	/// <param name="Format">Transformation to measure.</param>
	/// <param name="Html">Document held constant across runs.</param>
	/// <param name="Count">Number of transformations in the sample.</param>
	/// <returns>Elapsed milliseconds and bytes allocated per document.</returns>
	private static (double Ms, long Bytes) Measure(Func<string, ReadOnlyMemory<byte>> Format, string Html, int Count)
	{
		long Before = GC.GetTotalAllocatedBytes(true);
		long Start = Stopwatch.GetTimestamp();
		for (int i = 0; i < Count; i++)
		{
			Format(Html);
		}
		return (Stopwatch.GetElapsedTime(Start).TotalMilliseconds / Count, (GC.GetTotalAllocatedBytes(true) - Before) / Count);
	}

	/// <summary>Checks exact output before alternating both implementations over nine measured batches.</summary>
	/// <param name="Args">Directory containing unformatted UTF-8 HTML captures.</param>
	private static void Main(string[] Args)
	{
		string[] Files = Directory.GetFiles(Args.Single(), "*.html").Order().ToArray();
		ArgumentOutOfRangeException.ThrowIfZero(Files.Length);
		Console.WriteLine($"Runtime {Environment.Version}, server GC {System.Runtime.GCSettings.IsServerGC}");
		Console.WriteLine("Page,RawBytes,DomBytes,TokenBytes,Exact,UsedTokens,DomMs,TokenMs,DomAllocatedBytes,TokenAllocatedBytes");
		foreach (string FileName in Files)
		{
			string Html = File.ReadAllText(FileName);
			ReadOnlyMemory<byte> Dom = Baseline(Html);
			bool UsedTokens = TokenFormatter.TryFormat(Html, default, out ReadOnlyMemory<byte> Token);
			if (!UsedTokens)
			{
				Token = Baseline(Html);
			}
			bool Exact = Dom.Span.SequenceEqual(Token.Span);
			if (!Exact)
			{
				Environment.ExitCode = 1;
			}
			Measure(Baseline, Html, 15);
			Measure(Candidate, Html, 30);
			const int Batches = 9;
			(double Ms, long Bytes)[] A = new (double, long)[Batches];
			(double Ms, long Bytes)[] B = new (double, long)[Batches];
			for (int i = 0; i < Batches; i++)
			{
				if (i % 2 == 0)
				{
					A[i] = Measure(Baseline, Html, 10);
					B[i] = Measure(Candidate, Html, 30);
				}
				else
				{
					B[i] = Measure(Candidate, Html, 30);
					A[i] = Measure(Baseline, Html, 10);
				}
			}
			const int Mid = Batches / 2;
			Console.WriteLine(FormattableString.Invariant($"{Path.GetFileNameWithoutExtension(FileName)},{Encoding.UTF8.GetByteCount(Html)},{Dom.Length},{Token.Length},{Exact},{UsedTokens},{A.Select(x => x.Ms).Order().ElementAt(Mid):F3},{B.Select(x => x.Ms).Order().ElementAt(Mid):F3},{A.Select(x => x.Bytes).Order().ElementAt(Mid)},{B.Select(x => x.Bytes).Order().ElementAt(Mid)}"));
		}
	}
}
