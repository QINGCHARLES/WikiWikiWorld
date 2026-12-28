# Gemini development publisher

The [design](gemini-mcp-publishing.md) describes the target architecture. The executable implementation is development-only. It has no production switch. Use the [CRAFT acceptance prompt](gemini-craft-test.txt) after connecting Gemini.

## Current connection

Open the Git-ignored file `.local/gemini-dev/Gemini-url.txt` locally. Paste the entire line in the custom Connected Apps MCP URL field. Select no additional authentication for this temporary test. Treat the path as a bearer credential. Anyone with the URL can use all development tools until the process or tunnel stops. Keep it out of chat, version control and screenshots. Use the new publisher connection, not the old sandbox. Use view_pages and view_cover for visual review through native MCP image blocks. No local folder permission is required. The parent directory contains development credentials and the database.

The worker uses a separate SQLite backup and new sitefiles directory on port 7138. References to pre-existing images may be missing from this snapshot. The normal development site on 7126 is independent. The standard web application's development listeners bind to all interfaces. The MCP listener on 5199 is loopback-only. Only its private route is tunneled. The normal site and sandbox have no role in this connection.

## Repeat the test

On Windows use PowerShell 7.4 or newer with .NET 11, Python 3.12, Pillow, Poppler, Git, cloudflared and the development certificate. Use the development credentials procedure in PROJECT.md. A prepared copy of the database and PDF is already present. To initialize an empty instance, use SQLite online backup from the development database to a new `.local/gemini-dev/data/app.db`, and copy only approved regular PDFs to `.local/gemini-dev/sources`. Never replace a running database. The worker reads its scripts relative to the checkout root.

From the repository root, with previous test processes stopped, run

```powershell
dotnet build src/WikiWikiWorld.Web -c Release -p:BaseOutputPath=bin/Gemini/
dotnet build tools/Magazedia.Publisher -c Release
./tools/Magazedia.Publisher/Start-Development.ps1
dotnet run --file tools/CheckPublisher.cs
```

The launcher reports three process IDs and rotates the temporary URL. Reconnect Gemini after each fresh launch. Keep the PC awake. For an immediate write pause create an empty `.local/gemini-dev/STOP` file. Remove only that marker to resume. Stop the reported cloudflared, publisher and web processes to end the session. No autorun or production DNS changes are installed.

The publisher pins the development API to localhost, DevvyTheBot and the English host. It uses an isolated JWT, refreshes on expiry and preserves earlier drafts and receipts in `.local/gemini-dev/jobs`. On a timeout, inspect get_progress and compare get_article with the intended text before retrying. For images, prepare the same page and run publish_cover again to compare the original served bytes. A mismatch blocks replacement. Screenshots and review copies are local. An operator must keep job files private and retain or archive finished work. Recovery is per request, not a background job that restarts Gemini.

## OAuth integration pending registration

For the registered development client, start the publisher from the repository root without the temporary launcher. Set Publisher__Issuer, Publisher__Resource (public HTTPS MCP URL), Publisher__Subject and Publisher__ClientId. The ASP.NET Core JWT validator expects a signed access token for that resource, the authorized sub and client_id, and the magazedia.dev scope. Map the MCP route and protected-resource discovery through the named tunnel. Configure the provider's Gemini client, consent, PKCE and refresh policies externally. Prove discovery through the public hostname, token validation, scope denial, renewal, revocation and account isolation before using it. No issuer or named tunnel has been provisioned. This development executable grants a single editor scope. Production needs separate permissions, an isolated Windows identity, reviewed secrets and deployment approval.

## Verification

The integration fixtures use mcp-test and mcp-test-vol-4. Check their rendered development pages and get_history after a restart. The real CRAFT issue remains for Gemini. Verify the app can inspect the 180 pages, author the article, publish the original JPEG, handle a warning and add a link without manual shell steps. Record permission prompts and repeat in a new chat. The 19-tool smoke check covers discovery, annotations, the guide, the approved PDF, the existing publication and a rejected path. Run the web regression suite with `dotnet test tests/WikiWikiWorld.Web.Tests -c Release -p:BaseOutputPath=bin/Gemini/`.
