# Dataverse.ConnectionStringProvider.Modern

A lightweight **.NET 10** library that lets Dataverse applications accept a normal connection string, a path to a plain-text file, an environment variable, or a reference to an Azure Key Vault secret.

Calling code passes the configured value to one method. The provider returns the original connection string, the trimmed contents of the specified file, the environment variable value, or the secret retrieved securely from Key Vault. You can also configure multiple sources in fallback order.

Current release: **1.4.0**.

## Installation

```powershell
Install-Package Dataverse.ConnectionStringProvider.Modern
```

The package targets **.NET 10** (`net10.0`). It does not target .NET Framework. For .NET Framework 4.6.2, use the legacy `Dataverse.ConnectionStringProvider` package. Both packages expose the same client API in the `ConnectionStringProvider` namespace, so consuming code can use `ConnectionString.Get(...)` on either target framework.

## Usage

### Direct connection string

```csharp
using ConnectionStringProvider;

var configuredValue =
    "Url=https://example.crm.dynamics.com;" +
    "AuthType=ClientSecret;" +
    "ClientId=00000000-0000-0000-0000-000000000000;" +
    "ClientSecret=your-client-secret";

string connectionString = ConnectionString.Get(configuredValue);
```

A standalone value that does not start with `VaultUrl=`, `File=`, or `Env=` (case-insensitive) is returned unchanged. Prefix detection for a standalone value does not trim leading whitespace.

### Connection string from a file

Store the complete connection string in a plain-text file, for example `connection-string.txt`:

```text
Url=https://contoso.crm.dynamics.com;AuthType=ClientSecret;ClientId=00000000-0000-0000-0000-000000000000;ClientSecret=your-client-secret
```

Pass the file path with the `File=` prefix:

```csharp
using ConnectionStringProvider;

string connectionString = ConnectionString.Get("File=connection-string.txt");

// An absolute path is also supported. Use a verbatim C# string for Windows paths.
string absolutePathConnectionString =
    ConnectionString.Get(@"File=C:\secrets\connection-string.txt");
```

Expected format:

```text
File=<path-to-file>
```

- The `File=` prefix is case-insensitive and must appear at the beginning of its source entry, with no spaces around `=`. Supply a non-empty path; `File=` alone is not a valid file reference.
- Relative paths are resolved against the application's current working directory, not necessarily its executable directory. The process must have permission to read the file.
- After trimming the entry if it is part of a fallback chain, everything after `File=` is used as the path unchanged. Do not wrap the path in quotes or append a semicolon or other configuration entries. Spaces within the path are supported. The provider does not unquote the path or expand environment variables.
- Each call reads the entire file with `File.ReadAllText` and returns its contents after `Trim()`, removing leading and trailing whitespace, including a trailing newline. Internal whitespace is preserved. An empty or whitespace-only file returns an empty string when used alone; in a fallback chain it is skipped.
- The file should contain the connection string itself, not JSON, XML, or a `File=` assignment. Its contents are returned without validation or further resolution, even if they start with another source prefix.
- File-read errors, such as a missing file or insufficient permissions, propagate to the caller when no fallback is configured.
- File resolution does not require Azure CLI authentication and does not write informational console messages, regardless of `silent`.

The file contains plaintext credentials. Restrict access to it and keep it out of source control.

### Connection string from an environment variable

Set an environment variable in the process running the application (or in the shell or service that launches it), then use `Env=<variable-name>`:

```powershell
$env:My_Project_ConnStr = 'Url=https://contoso.crm.dynamics.com;AuthType=ClientSecret;ClientId=example;ClientSecret=example'
```

```csharp
string connectionString = ConnectionString.Get("Env=My_Project_ConnStr");
```

The `Env=` prefix is case-insensitive. Surrounding whitespace is removed from the variable name, which follows the operating system's case rules. The provider returns a nonblank value unchanged and does not parse it as another source. An unset, empty, or whitespace-only variable fails resolution; in a fallback chain, the provider tries the next source.

#### Persist the variable on Windows

To set the variable system-wide, open **Command Prompt (`cmd.exe`) as Administrator** and run:

```bat
setx My_Project_ConnStr "Url=https://contoso.crm.dynamics.com" /M
```

Omit `/M` to persist the variable for your Windows account only. The example uses a dummy value to test the lookup, not to authenticate to Dataverse.

`setx` does not update the current Command Prompt or any already-running app. Restart the terminal or IDE you use to launch the app, then check that the variable is visible without printing its value:

```bat
if defined My_Project_ConnStr echo My_Project_ConnStr is set
```

Keep using `Env=My_Project_ConnStr` in your app configuration. For a connection string that contains a real client secret, prefer [Azure Key Vault](#azure-key-vault-secret) over a system-wide environment variable.

### Azure Key Vault secret

Store the complete Dataverse connection string as an Azure Key Vault secret, then provide the vault URL and secret name:

```csharp
using ConnectionStringProvider;

var configuredValue =
    "VaultUrl=https://your-vault.vault.azure.net/;" +
    "Key=DataverseConnectionString";

string connectionString = ConnectionString.Get(configuredValue);
```

Expected format:

```text
VaultUrl=https://<vault-name>.vault.azure.net/;Key=<secret-name>
```

Start the Key Vault source with `VaultUrl=`, followed by `Key=<secret-name>`. Both field names are case-insensitive.

### Fallback connection strings

Separate sources with `||` to try them from left to right:

```csharp
var configuredValue =
    "VaultUrl=https://contoso.vault.azure.net/; Key=DataverseConnectionString" +
    " || Env=MyConnStr || File=connfile.txt";

string connectionString = ConnectionString.Get(configuredValue);
```

In this example, the provider tries Key Vault first, then the environment variable, then the file. A failed lookup, blank result, or blank entry advances to the next source. The first nonblank result is returned. A direct connection string can also be used as a fallback; it is not validated, so put it last if you want the other sources tried first.

Whitespace around each entry in a chain is ignored. `||` is reserved in the configured value and has no escape syntax. A `||` inside the value retrieved from a file, environment variable, or Key Vault secret is returned literally.

If no source succeeds, the exception message includes details for each failed attempt in order. A standalone Key Vault failure exposes the underlying error details instead of a generic aggregate error.

### Console output

Pass `silent: true` to suppress informational console messages for direct values and Azure Key Vault retrieval:

```csharp
string connectionString = ConnectionString.Get(configuredValue, silent: true);
```

File and environment variable lookups do not write informational messages. This option does not suppress exceptions.

## Authentication

Authentication is required only for Azure Key Vault references, not for direct connection strings, files, or environment variables.

Azure Key Vault access uses the current Azure SDKs, `Azure.Identity` and `Azure.Security.KeyVault.Secrets`. The provider deliberately uses `AzureCliCredential`, so local authentication comes from the identity established through the Azure CLI:

```powershell
az login
```

If the browser-based sign-in flow cannot be opened directly—for example, when working through Citrix—use device-code authentication instead:

```powershell
az login --use-device-code
```

The authenticated identity must have permission to read the requested Key Vault secret.

## Building and packaging

Build the modern project in Release mode:

```powershell
dotnet build ConnectionStringProviderModern\ConnectionStringProviderModern.csproj --configuration Release
```

Every successful Release build creates:

```text
ConnectionStringProviderModern\bin\NuGet\Dataverse.ConnectionStringProvider.Modern.1.4.0.nupkg
```

The NuGet version comes from the project's `<Version>` property, set to `1.4.0` for this release. The SDK derives assembly and file versions of `1.4.0.0`.

## Tests

See the [test guide](../INTEGRATION_TESTS.md) for local source and fallback tests and Azure Key Vault integration-test setup.

## License

Licensed under the [MIT License](https://opensource.org/license/mit/).
