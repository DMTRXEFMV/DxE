using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;

// Compiled instead of src/ReleaseKey.cs in this test process only.
internal static class ReleaseKey {
    internal static string Blob;
}

internal static class ChannelTest {
    private static string Package(string dir, int version, RSACryptoServiceProvider signer) {
        string path = Path.Combine(dir, Release.Name(version));
        using (var buffer = new MemoryStream())
        using (var writer = new BinaryWriter(buffer)) {
            writer.Write(Encoding.ASCII.GetBytes("DXE2"));
            writer.Write(version);
            foreach (string file in Release.Files) {
                // Inert test data. These files are checked and unpacked but never launched.
                byte[] sample = Encoding.UTF8.GetBytes("sample-" + version + "-" + file);
                writer.Write(sample.Length);
                writer.Write(sample);
            }
            writer.Flush();
            writer.Write(signer.SignData(buffer.ToArray(), "SHA256"));
            writer.Flush();
            File.WriteAllBytes(path, buffer.ToArray());
        }
        return path;
    }

    public static void Main(string[] args) {
        string dir = Path.Combine(args[0], Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        using (var signer = new RSACryptoServiceProvider(3072)) {
            signer.PersistKeyInCsp = false;
            ReleaseKey.Blob = Convert.ToBase64String(signer.ExportCspBlob(false));
            Upgrade.Run(new[] { dir, Package(dir, 1, signer), Package(dir, 2, signer) });
        }
    }
}
