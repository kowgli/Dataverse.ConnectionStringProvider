# Integration tests

Both integration-test projects exercise their respective `ConnectionString.Get` implementation. Azure Key Vault tests retrieve a real secret through the provider rather than using the Azure SDK directly.

## Coverage

Both test projects run the same local tests for direct strings, `Env=` lookups, file reads, left-to-right fallback, and diagnostics when no source works. The tests use temporary files and uniquely named process environment variables, then clean them up. An unsupported Key Vault URI exercises the SDK failure path without contacting Azure.

## Run local tests without Azure

Exclude the `Integration` category to run both suites without a vault URL or Azure CLI login:

```powershell
dotnet test ConnectionStringProvider.IntegrationTests.Net462 --filter "TestCategory!=Integration"
dotnet test ConnectionStringProviderModern.IntegrationTests --filter "TestCategory!=Integration"
```

Run these commands from the repository root. The modern project requires a .NET 10 SDK; the .NET Framework project requires Windows and the .NET Framework 4.6.2 targeting/build tools.

## Azure Key Vault configuration

The vault URL is intentionally not stored in source control. Set this environment variable in your user profile:

```powershell
[Environment]::SetEnvironmentVariable(
    "CONNECTION_STRING_PROVIDER_TEST_VAULT_URL",
    "https://your-test-vault.vault.azure.net/",
    "User")
```

Restart the terminal or IDE after setting a persistent variable, or set it for the current PowerShell process:

```powershell
$env:CONNECTION_STRING_PROVIDER_TEST_VAULT_URL = "https://your-test-vault.vault.azure.net/"
```

Each Key Vault test resolves `VaultUrl=<configured-vault-url>; Key=TEST-SECRET` through the provider and expects the secret's value to be `12345`. The signed-in identity must have permission to read `TEST-SECRET`.

Authenticate before running the full suites:

```powershell
az login
dotnet test ConnectionStringProvider.IntegrationTests.Net462
dotnet test ConnectionStringProviderModern.IntegrationTests
```

If browser-based sign-in is unavailable, use `az login --use-device-code` instead. Running the full suites without a configured vault URL or a usable Azure CLI identity will fail the Key Vault tests; the local tests do not require either.
