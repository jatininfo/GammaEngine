using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace GammaEngine.Desktop.Services
{
    public class SecureSettingsStore
    {
        private readonly string _filePath;

        public SecureSettingsStore()
        {
            var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            var dir = Path.Combine(appData, "GammaEngine");
            Directory.CreateDirectory(dir);
            _filePath = Path.Combine(dir, "settings.json");
        }

        public void Save<T>(T obj)
        {
            var json = JsonSerializer.Serialize(obj);
            var encrypted = Protect(json);
            File.WriteAllBytes(_filePath, encrypted);
        }

        public T? Load<T>() where T : class
        {
            if (!File.Exists(_filePath)) return null;
            try
            {
                var encrypted = File.ReadAllBytes(_filePath);
                var json = Unprotect(encrypted);
                return JsonSerializer.Deserialize<T>(json);
            }
            catch
            {
                return null;
            }
        }

        private static byte[] Protect(string plain)
        {
            var data = Encoding.UTF8.GetBytes(plain);
            return ProtectedData.Protect(data, null, DataProtectionScope.CurrentUser);
        }

        private static string Unprotect(byte[] encrypted)
        {
            var data = ProtectedData.Unprotect(encrypted, null, DataProtectionScope.CurrentUser);
            return Encoding.UTF8.GetString(data);
        }
    }
}
