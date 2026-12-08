using Microsoft.Azure.KeyVault;
using Microsoft.Azure.Services.AppAuthentication;
using System;

namespace ConnectionStringProvider
{
    public static partial class ConnectionString
    {
        private static void ValidateInput(string connectionString)
        {
            if (string.IsNullOrEmpty(connectionString))
            {
                throw new ArgumentNullException(nameof(connectionString));
            }
        }

        private static string ReadKeyVaultSecret(Uri vaultUri, string secretName)
        {
            try
            {
                var tokenCallback = new AzureServiceTokenProvider("RunAs=Developer; DeveloperTool=AzureCli").KeyVaultTokenCallback;
                var authCallback = new KeyVaultClient.AuthenticationCallback(tokenCallback);
                using (var client = new KeyVaultClient(authCallback))
                {
                    // Unlike Result, GetResult propagates the underlying Azure exception directly.
                    var retrievedSecret = client.GetSecretAsync(vaultUri.AbsoluteUri.TrimEnd('/'), secretName)
                        .GetAwaiter().GetResult();
                    return retrievedSecret?.Value;
                }
            }
            catch (AzureServiceTokenProviderException ex)
            {
                throw CreateAzureCliAuthenticationException(ex);
            }
        }
    }
}
