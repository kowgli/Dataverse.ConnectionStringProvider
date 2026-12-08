using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace ConnectionStringProvider
{
    /// <summary>
    /// Resolves connection strings from direct values, files, environment variables, or Azure Key Vault.
    /// </summary>
    public static partial class ConnectionString
    {
        private const string FilePrefix = "File=";
        private const string EnvironmentPrefix = "Env=";
        private const string VaultPrefix = "VaultUrl=";
        private const string FallbackSeparator = "||";

        /// <summary>
        /// Resolves the first available connection string from the configured sources.
        /// </summary>
        /// <param name="connectionString">
        /// A direct value, a File=&lt;path&gt; reference, an Env=&lt;name&gt; reference, or a
        /// VaultUrl=&lt;url&gt;;Key=&lt;secret-name&gt; reference. Prefixes are case-insensitive.
        /// Separate fallback sources with || to try them from left to right.
        /// </param>
        /// <param name="silent">When true, suppresses informational console messages.</param>
        /// <remarks>
        /// Single sources are not trimmed before prefix detection. Fallback entries are trimmed; a failed
        /// lookup or a blank result advances to the next entry. If every entry fails, the exception includes
        /// details for each attempt. Retrieved values are not parsed again. File contents are trimmed;
        /// nonblank environment variable values are returned unchanged.
        /// </remarks>
        public static string Get(string connectionString, bool silent = false)
        {
            ValidateInput(connectionString);

            if (!connectionString.Contains(FallbackSeparator))
            {
                return Resolve(connectionString, silent);
            }

            var failures = new List<Exception>();
            foreach (string entry in connectionString.Split(new[] { FallbackSeparator }, StringSplitOptions.None))
            {
                try
                {
                    string source = entry.Trim();
                    if (source.Length == 0)
                    {
                        throw new ArgumentException("Connection string source is empty.", nameof(connectionString));
                    }

                    string value = Resolve(source, silent);
                    if (string.IsNullOrWhiteSpace(value))
                    {
                        throw new InvalidOperationException("The source returned an empty or whitespace-only connection string.");
                    }

                    return value;
                }
                catch (Exception ex)
                {
                    failures.Add(ex);
                }
            }

            string details = string.Join(Environment.NewLine,
                failures.Select((error, index) => $"Source {index + 1}: {error.Message}"));
            throw new InvalidOperationException(
                $"None of the connection string sources could be resolved.{Environment.NewLine}{details}",
                new AggregateException(failures));
        }

        private static string Resolve(string source, bool silent)
        {
            if (source.StartsWith(FilePrefix, StringComparison.OrdinalIgnoreCase))
            {
                string path = source.Substring(FilePrefix.Length);
                if (path.Length == 0)
                {
                    throw new ArgumentException("A File= reference must specify a path.");
                }

                return File.ReadAllText(path).Trim();
            }

            if (source.StartsWith(EnvironmentPrefix, StringComparison.OrdinalIgnoreCase))
            {
                string name = source.Substring(EnvironmentPrefix.Length).Trim();
                if (name.Length == 0)
                {
                    throw new ArgumentException("An Env= reference must specify an environment variable name.");
                }

                var value = Environment.GetEnvironmentVariable(name);
                if (string.IsNullOrWhiteSpace(value))
                {
                    throw new InvalidOperationException($"Environment variable '{name}' is not set or is empty or whitespace-only.");
                }

                return value;
            }

            if (source.StartsWith(VaultPrefix, StringComparison.OrdinalIgnoreCase))
            {
                if (!silent) { Console.WriteLine("Detected Azure Key Vault connection string. Trying to retrieve..."); }

                var (vaultUri, secretName) = ParseKeyVaultConfig(source);
                string value = ReadKeyVaultSecret(vaultUri, secretName);

                if (!silent && !string.IsNullOrWhiteSpace(value))
                {
                    Console.WriteLine("Connection string successfully retrieved.");
                }

                return value;
            }

            if (!silent) { Console.WriteLine("Detected Dataverse connection string. Using explicitly."); }
            return source;
        }

        private static (Uri VaultUri, string SecretName) ParseKeyVaultConfig(string connectionString)
        {
            string vaultUrl = string.Empty;
            string secretName = string.Empty;

            foreach (string part in connectionString.Split(';'))
            {
                int separatorIndex = part.IndexOf('=');
                if (separatorIndex < 0)
                {
                    continue;
                }

                string name = part.Substring(0, separatorIndex).Trim();
                string value = part.Substring(separatorIndex + 1).Trim();

                if (name.Equals("VaultUrl", StringComparison.OrdinalIgnoreCase))
                {
                    vaultUrl = value;
                }
                else if (name.Equals("Key", StringComparison.OrdinalIgnoreCase))
                {
                    secretName = value;
                }
            }

            if (vaultUrl.Length == 0)
            {
                throw new ArgumentException("Azure Key Vault configuration must contain a non-empty VaultUrl value.", nameof(connectionString));
            }

            if (!Uri.TryCreate(vaultUrl, UriKind.Absolute, out var vaultUri))
            {
                throw new ArgumentException($"Azure Key Vault configuration contains an invalid VaultUrl: '{vaultUrl}'.", nameof(connectionString));
            }

            if (secretName.Length == 0)
            {
                throw new ArgumentException("Azure Key Vault configuration must contain a non-empty Key value.", nameof(connectionString));
            }

            return (vaultUri, secretName);
        }

        private static Exception CreateAzureCliAuthenticationException(Exception innerException) =>
            new InvalidOperationException(
                "Unable to log into Azure Key Vault.\r\n" +
                "Run \"az login\" to obtain a token.\r\n" +
                "Requires Azure CLI - https://aka.ms/installazurecliwindows\r\n" +
                $"Details: {innerException.Message}",
                innerException);
    }
}
