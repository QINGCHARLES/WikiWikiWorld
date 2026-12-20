using Microsoft.EntityFrameworkCore;

namespace WikiWikiWorld.Web.SignIn;

/// <summary>
/// Stores OpenIddict's clients and tokens in the application database. It is separate from
/// <see cref="WikiWikiWorldDbContext"/>, which needs a wiki site for every request.
/// </summary>
/// <param name="Options">The context options; <c>UseOpenIddict</c> supplies the entities.</param>
/// <remarks>The tables are created by <c>AddCentralSignIn.sql</c>, not by EF migrations.</remarks>
public sealed class SignInDbContext(DbContextOptions<SignInDbContext> Options) : DbContext(Options);
