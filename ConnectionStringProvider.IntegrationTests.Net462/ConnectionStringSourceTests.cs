using System;
using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ConnectionStringProvider.Tests
{
    [TestClass]
    public sealed class ConnectionStringSourceTests
    {
        [TestMethod]
        public void Get_ReturnsEnvironmentValueUnchangedAndDoesNotResolveItAgain()
        {
            string name = NewVariableName();
            const string expected = "  File=literal.txt || Env=NotAnotherSource  ";
            Environment.SetEnvironmentVariable(name, expected);
            try
            {
                Assert.AreEqual(expected, ConnectionString.Get($"eNv={name}", silent: true));
            }
            finally
            {
                Environment.SetEnvironmentVariable(name, null);
            }
        }

        [TestMethod]
        public void Get_ReportsMissingEnvironmentVariable()
        {
            string name = NewVariableName();

            var error = Assert.ThrowsExactly<InvalidOperationException>(
                () => ConnectionString.Get($"Env={name}", silent: true));

            StringAssert.Contains(error.Message, name);
        }

        [TestMethod]
        public void Get_RejectsAnEmptyEnvironmentVariableName()
        {
            Assert.ThrowsExactly<ArgumentException>(() => ConnectionString.Get("Env=", silent: true));
        }

        [TestMethod]
        public void Get_FallsBackFromInvalidVaultConfigurationToEnvironmentBeforeDirectValue()
        {
            string name = NewVariableName();
            const string expected = "Url=https://example.crm.dynamics.com";
            Environment.SetEnvironmentVariable(name, expected);
            try
            {
                string config = $"VaultUrl=invalid; Key=Secret || Env={name} || Url=https://fallback.crm.dynamics.com";

                Assert.AreEqual(expected, ConnectionString.Get(config, silent: true));
            }
            finally
            {
                Environment.SetEnvironmentVariable(name, null);
            }
        }

        [TestMethod]
        public void Get_FallsBackFromMissingEnvironmentVariableToFile()
        {
            string path = Path.GetTempFileName();
            try
            {
                File.WriteAllText(path, "  Url=https://example.crm.dynamics.com\r\n");
                string fileSource = $"fIlE={path}";
                const string expected = "Url=https://example.crm.dynamics.com";

                Assert.AreEqual(expected, ConnectionString.Get(fileSource, silent: true));
                Assert.AreEqual(expected, ConnectionString.Get($"Env={NewVariableName()} || {fileSource}", silent: true));
            }
            finally
            {
                File.Delete(path);
            }
        }

        [TestMethod]
        public void Get_FallsBackFromBlankValuesAndEntriesToDirectValue()
        {
            string name = NewVariableName();
            string path = Path.GetTempFileName();
            try
            {
                Environment.SetEnvironmentVariable(name, "  ");
                File.WriteAllText(path, "  \r\n");
                string fileSource = $"File={path}";
                const string expected = "Url=https://example.crm.dynamics.com";

                Assert.AreEqual(string.Empty, ConnectionString.Get(fileSource, silent: true));
                Assert.AreEqual(expected, ConnectionString.Get($"Env={name} || || {fileSource} || {expected}", silent: true));
            }
            finally
            {
                Environment.SetEnvironmentVariable(name, null);
                File.Delete(path);
            }
        }

        [TestMethod]
        public void Get_ReportsEachErrorWhenAllSourcesFail()
        {
            string name = NewVariableName();
            string missingFile = $"{Guid.NewGuid():N}.txt";
            string config = $"vaulturl=https://example.vault.azure.net/ || Env={name} || FILE={missingFile}";

            var error = Assert.ThrowsExactly<InvalidOperationException>(() => ConnectionString.Get(config, silent: true));

            StringAssert.Contains(error.Message, "Source 1: Azure Key Vault configuration must contain a non-empty Key value.");
            StringAssert.Contains(error.Message, $"Source 2: Environment variable '{name}'");
            StringAssert.Contains(error.Message, missingFile);
            Assert.IsInstanceOfType<AggregateException>(error.InnerException);
            Assert.AreEqual(3, ((AggregateException)error.InnerException).InnerExceptions.Count);
        }

        [TestMethod]
        public void Get_ReportsUnderlyingVaultClientFailureAndCanFallBack()
        {
            // A file URI cannot be used by the HTTP client and fails without accessing Azure.
            const string vaultSource = "VaultUrl=file:///unused-vault;Key=SomeSecret";
            const string expected = "Url=https://example.crm.dynamics.com";

            var error = Assert.Throws<Exception>(() => ConnectionString.Get(vaultSource, silent: true));

            Assert.IsFalse(error is AggregateException, error.ToString());
            Assert.IsFalse(string.IsNullOrWhiteSpace(error.Message));
            Assert.AreEqual(expected, ConnectionString.Get($"{vaultSource} || {expected}", silent: true));
        }

        private static string NewVariableName() => $"CONNECTION_STRING_PROVIDER_TEST_{Guid.NewGuid():N}";
    }
}
