using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace ProjectsManagement.Remote;

/// <summary>
/// The agent's HTTPS certificate. It is self-signed: clients do not trust it through Windows,
/// they remember its fingerprint when pairing and refuse any other certificate afterwards.
/// </summary>
public static class AgentCertificate
{
    private const string FileName = "agent-certificate.bin";

    /// <summary>Loads the certificate from <paramref name="folder"/>, creating it on first use.</summary>
    /// <remarks>The file is encrypted for the current Windows user (DPAPI).</remarks>
    public static X509Certificate2 LoadOrCreate(string folder)
    {
        var path = Path.Combine(folder, FileName);

        if (File.Exists(path))
        {
            var stored = ProtectedData.Unprotect(File.ReadAllBytes(path), null, DataProtectionScope.CurrentUser);
            return X509CertificateLoader.LoadPkcs12(stored, null, X509KeyStorageFlags.UserKeySet);
        }

        var pfx = CreatePfx();
        File.WriteAllBytes(path, ProtectedData.Protect(pfx, null, DataProtectionScope.CurrentUser));
        return X509CertificateLoader.LoadPkcs12(pfx, null, X509KeyStorageFlags.UserKeySet);
    }

    private static byte[] CreatePfx()
    {
        using var key = RSA.Create(2048);
        var request = new CertificateRequest(
            $"CN=Projects Management agent ({Environment.MachineName})",
            key,
            HashAlgorithmName.SHA256,
            RSASignaturePadding.Pkcs1);

        request.CertificateExtensions.Add(new X509BasicConstraintsExtension(false, false, 0, false));
        request.CertificateExtensions.Add(new X509KeyUsageExtension(
            X509KeyUsageFlags.DigitalSignature | X509KeyUsageFlags.KeyEncipherment, false));
        request.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension(
            [new Oid("1.3.6.1.5.5.7.3.1")], false)); // server authentication

        var names = new SubjectAlternativeNameBuilder();
        names.AddDnsName(Environment.MachineName);
        names.AddDnsName("localhost");
        request.CertificateExtensions.Add(names.Build());

        using var certificate = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddYears(10));
        return certificate.Export(X509ContentType.Pfx);
    }
}
