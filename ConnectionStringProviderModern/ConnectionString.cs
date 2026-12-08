using Azure.Identity;
using Azure.Security.KeyVault.Secrets;

namespace ConnectionStringProvider;

public static partial class ConnectionString
{
    private static void ValidateInput(string connectionString) =>
        ArgumentException.ThrowIfNullOrEmpty(connectionString);

    private static string ReadKeyVaultSecret(Uri vaultUri, string secretName)
    {
        try
        {
            // AzureCliCredential deliberately uses only the identity cached by `az login`,
            // matching the legacy RunAs=Developer;DeveloperTool=AzureCli behavior.
            var client = new SecretClient(vaultUri, new AzureCliCredential());
            return client.GetSecret(secretName).Value.Value;
        }
        catch (CredentialUnavailableException ex)
        {
            throw CreateAzureCliAuthenticationException(ex);
        }
        catch (AuthenticationFailedException ex)
        {
            throw CreateAzureCliAuthenticationException(ex);
        }
    }
}
