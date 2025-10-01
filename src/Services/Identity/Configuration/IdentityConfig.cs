using Duende.IdentityServer;
using Duende.IdentityServer.Models;
using Microsoft.Extensions.Configuration;

namespace Identity.Configuration
{
    public static class IdentityConfig
    {
        public static IEnumerable<Client> GetClients(IConfiguration configuration)
        {
            var webClientSecret = configuration["IdentityServer:Clients:Web:Secret"];
            var mobileClientSecret = configuration["IdentityServer:Clients:Mobile:Secret"];

            return new List<Client>
            {
                new Client
                {
                    ClientId = "web",
                    ClientName = "Web Application",
                    AllowedGrantTypes = GrantTypes.Code,
                    RequirePkce = true,
                    RequireClientSecret = true,
                    ClientSecrets = { new Secret(webClientSecret.Sha256()) },

                    RedirectUris = { configuration["IdentityServer:Clients:Web:RedirectUris"] ?? "" },
                    PostLogoutRedirectUris = { configuration["IdentityServer:Clients:Web:PostLogoutRedirectUris"] ?? "" },
                    FrontChannelLogoutUri = configuration["IdentityServer:Clients:Web:FrontChannelLogoutUri"],

                    AllowedScopes =
                    {
                        IdentityServerConstants.StandardScopes.OpenId,
                        IdentityServerConstants.StandardScopes.Profile,
                        IdentityServerConstants.StandardScopes.Email,
                        "roles",
                        "api"
                    },

                    AccessTokenLifetime = 3600,
                    IdentityTokenLifetime = 300,
                    RefreshTokenUsage = TokenUsage.OneTimeOnly,
                    RefreshTokenExpiration = TokenExpiration.Sliding,
                    SlidingRefreshTokenLifetime = 2592000,
                    UpdateAccessTokenClaimsOnRefresh = true
                },

                new Client
                {
                    ClientId = "mobile",
                    ClientName = "Mobile Application",
                    AllowedGrantTypes = GrantTypes.Code,
                    RequirePkce = true,
                    RequireClientSecret = !string.IsNullOrEmpty(mobileClientSecret),
                    ClientSecrets = !string.IsNullOrEmpty(mobileClientSecret)
                        ? new[] { new Secret(mobileClientSecret.Sha256()) }
                        : new List<Secret>(),

                    RedirectUris = { configuration["IdentityServer:Clients:Mobile:RedirectUris"] ?? "" },
                    PostLogoutRedirectUris = { configuration["IdentityServer:Clients:Mobile:PostLogoutRedirectUris"] ?? "" },

                    AllowedScopes =
                    {
                        IdentityServerConstants.StandardScopes.OpenId,
                        IdentityServerConstants.StandardScopes.Profile,
                        IdentityServerConstants.StandardScopes.Email,
                        "roles",
                        "api"
                    },

                    AllowOfflineAccess = true,
                    RefreshTokenUsage = TokenUsage.OneTimeOnly
                }
            };
        }

        public static IEnumerable<IdentityResource> GetIdentityResources()
        {
            return new List<IdentityResource>
            {
                new IdentityResources.OpenId(),
                new IdentityResources.Profile(),
                new IdentityResources.Email(),
                new IdentityResource("roles", "User roles", new[] { "role" })
            };
        }

        public static IEnumerable<ApiScope> GetApiScopes()
        {
            return new List<ApiScope>
            {
                new ApiScope("api", "Main API")
            };
        }

        public static IEnumerable<ApiResource> GetApiResources()
        {
            return new List<ApiResource>
            {
                new ApiResource("api", "Main API")
                {
                    Scopes = { "api" },
                    UserClaims = { "role", "email", "given_name", "family_name" }
                }
            };
        }
    }
}