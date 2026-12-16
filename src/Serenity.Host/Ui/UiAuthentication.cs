using System.Security.Cryptography;
using System.Text;

namespace Serenity.Host.Ui;

/// <summary>
/// One password for the whole interface (<c>Serenity:Ui:Password</c>); without it the interface is open to the LAN.
/// A successful login sets a cookie for 30 days.
/// </summary>
internal static class UiAuthentication
{
    private const string Cookie = "serenity-ui";

    public static void Map(WebApplication app, string? password)
    {
        if (string.IsNullOrEmpty(password))
        {
            return;
        }

        string token = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes("serenity-ui:" + password)));

        app.Use(async (context, next) =>
        {
            string path = context.Request.Path.Value ?? string.Empty;
            bool open = path is "/login" || path.StartsWith("/_framework", StringComparison.Ordinal);
            if (open || context.Request.Cookies[Cookie] == token)
            {
                await next(context).ConfigureAwait(false);
                return;
            }

            context.Response.Redirect("/login");
        });

        app.MapGet("/login", (HttpContext context) => Results.Content(Page(failed: context.Request.Query.ContainsKey("failed")), "text/html"));
        app.MapPost("/login", async (HttpContext context) =>
        {
            IFormCollection form = await context.Request.ReadFormAsync().ConfigureAwait(false);
            if (CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(form["password"].ToString()), Encoding.UTF8.GetBytes(password)))
            {
                context.Response.Cookies.Append(Cookie, token, new CookieOptions { HttpOnly = true, SameSite = SameSiteMode.Strict, MaxAge = TimeSpan.FromDays(30) });
                return Results.Redirect("/");
            }

            return Results.Redirect("/login?failed");
        }).DisableAntiforgery();
    }

    private static string Page(bool failed) => $$"""
        <!DOCTYPE html><html><head><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1"><title>Serenity</title>
        <style>body{font-family:system-ui,sans-serif;background:#f5f6f8;display:grid;place-items:center;height:100vh;margin:0}
        form{background:#fff;padding:32px;border-radius:12px;box-shadow:0 2px 12px #0001;display:grid;gap:12px;width:280px}
        h1{margin:0 0 4px;font-size:20px}input,button{font:inherit;padding:10px;border-radius:8px;border:1px solid #ccd}
        button{background:#3b5bdb;color:#fff;border:0;cursor:pointer}.e{color:#c92a2a;font-size:14px}</style></head>
        <body><form method="post"><h1>Serenity</h1>{{(failed ? "<div class=\"e\">Wrong password</div>" : string.Empty)}}
        <input type="password" name="password" placeholder="Password" autofocus><button>Sign in</button></form></body></html>
        """;
}
