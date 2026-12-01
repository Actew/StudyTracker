namespace StudyTracker.API.Security;

// Keep JavaScript outside Swagger's JSON-in-JavaScript interceptor serialization.
public static class SwaggerCsrf
{
    public const string Script = """
        window.studyTrackerCsrf = (request) => {
            return (async () => {
                const url = new URL(request.url, window.location.origin);
                const method = (request.method || "GET").toUpperCase();

                const isSameOrigin =
                    url.origin === window.location.origin;

                const isAuthRequest =
                    url.pathname.toLowerCase().startsWith("/api/auth/");

                const needsCsrf =
                    ["POST", "PUT", "PATCH", "DELETE"].includes(method);

                if (!isSameOrigin || !isAuthRequest || !needsCsrf) {
                    return request;
                }

                const headers = new Headers(request.headers || {});
                const authorization = headers.get("Authorization");

                const csrfResponse = await fetch("/api/Auth/csrf", {
                    credentials: "same-origin",
                    cache: "no-store",
                    headers: authorization
                        ? { "Authorization": authorization }
                        : {}
                });

                if (!csrfResponse.ok) {
                    throw new Error("Could not get a CSRF token.");
                }

                const data = await csrfResponse.json();

                if (!data.csrfToken) {
                    throw new Error("The CSRF response did not contain a token.");
                }

                request.headers = request.headers || {};
                request.headers["X-CSRF-TOKEN"] = data.csrfToken;

                return request;
            })();
        };
        """;
}
