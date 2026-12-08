namespace Mma.Common.Helpers;

public static class EncryptionHelper
{
    private const string V2Prefix = "v2:";
    private const int NonceSize = 12;
    private const int TagSize = 16;
    private const int KeySize = 32;
    private const int Pbkdf2Iterations = 100_000;
    private static readonly byte[] V2KeySalt = "Mma.Common.EncryptionHelper.v2"u8.ToArray();

    private static string? _configuredSecret;
    private static string? _cachedKeySecret;
    private static byte[]? _cachedV2Key;
    private static readonly object KeyLock = new();

    private static readonly Lazy<string> ConfigSecret = new(LoadSecretFromConfig);

    /// <summary>
    /// Optionally configures the encryption secret at startup (preferred over reading appsettings.json lazily).
    /// </summary>
    public static void ConfigureSecret(string secret)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(secret);
        lock (KeyLock)
        {
            _configuredSecret = secret;
            _cachedKeySecret = null;
            _cachedV2Key = null;
        }
    }

    private static string Secret => _configuredSecret ?? ConfigSecret.Value;

    private static string LoadSecretFromConfig()
    {
        var envSecret = Environment.GetEnvironmentVariable("Secrets__EncryptionSecret");
        if (!string.IsNullOrWhiteSpace(envSecret))
        {
            return envSecret;
        }

        var env = Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT") ?? "Production";
        var builder = new ConfigurationBuilder()
            .AddJsonFile("appsettings.json", optional: true, reloadOnChange: false)
            .AddJsonFile($"appsettings.{env}.json", optional: true, reloadOnChange: false);

        var configuration = builder.Build();
        var secret = configuration.GetSection("Secrets").GetValue<string>("EncryptionSecret");
        if (string.IsNullOrWhiteSpace(secret))
        {
            throw new InvalidOperationException("Secrets:EncryptionSecret is not configured.");
        }

        return secret;
    }

    private static byte[] GetV2Key()
    {
        var secret = Secret;
        lock (KeyLock)
        {
            if (_cachedV2Key is not null && string.Equals(_cachedKeySecret, secret, StringComparison.Ordinal))
            {
                return _cachedV2Key;
            }

            _cachedV2Key = Rfc2898DeriveBytes.Pbkdf2(
                Encoding.UTF8.GetBytes(secret),
                V2KeySalt,
                Pbkdf2Iterations,
                HashAlgorithmName.SHA256,
                KeySize);
            _cachedKeySecret = secret;
            return _cachedV2Key;
        }
    }

    public static string Encrypt(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        var key = GetV2Key();
        var plainBytes = Encoding.UTF8.GetBytes(text);
        var payload = new byte[NonceSize + TagSize + plainBytes.Length];
        var nonce = payload.AsSpan(0, NonceSize);
        var tag = payload.AsSpan(NonceSize, TagSize);
        var cipher = payload.AsSpan(NonceSize + TagSize, plainBytes.Length);

        RandomNumberGenerator.Fill(nonce);
        using var aesGcm = new AesGcm(key, TagSize);
        aesGcm.Encrypt(nonce, plainBytes, cipher, tag);

        return V2Prefix + ToBase64ForUrl(Convert.ToBase64String(payload));
    }

    public static string Decrypt(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        if (text.StartsWith(V2Prefix, StringComparison.Ordinal))
        {
            var encoded = FromBase64ForUrl(text[V2Prefix.Length..]);
            var payload = Convert.FromBase64String(encoded);
            if (payload.Length < NonceSize + TagSize)
            {
                throw new CryptographicException("Invalid v2 ciphertext payload.");
            }

            var key = GetV2Key();
            var nonce = payload.AsSpan(0, NonceSize);
            var tag = payload.AsSpan(NonceSize, TagSize);
            var cipher = payload.AsSpan(NonceSize + TagSize);
            var plainBytes = new byte[cipher.Length];

            using var aesGcm = new AesGcm(key, TagSize);
            aesGcm.Decrypt(nonce, cipher, tag, plainBytes);
            return Encoding.UTF8.GetString(plainBytes);
        }

        // Legacy v1 fallback for pre-10.0.2 persisted ciphertexts
        var legacyBase64 = FromBase64ForUrl(text);
        using var aes = Aes.Create();
        var encryptedData = Convert.FromBase64String(legacyBase64);
        var salt = Encoding.ASCII.GetBytes(Secret.Length.ToString());
#pragma warning disable SYSLIB0041
        using var secretKey = new PasswordDeriveBytes(Secret, salt);
#pragma warning restore SYSLIB0041
        using var decryptor = aes.CreateDecryptor(secretKey.GetBytes(16), secretKey.GetBytes(16));
        using var memoryStream = new MemoryStream(encryptedData);
        using var cryptoStream = new CryptoStream(memoryStream, decryptor, CryptoStreamMode.Read);
        using var outputStream = new MemoryStream();
        cryptoStream.CopyTo(outputStream);
        return Encoding.Unicode.GetString(outputStream.ToArray());
    }

    [Obsolete("Unsalted MD5 is insecure. Use PasswordHasher for password hashing.")]
    public static string EncryptMD5(string originalPassword)
    {
        Byte[] originalBytes = null;
        Byte[] encodedBytes = null;
        MD5 md5 = null;
        try
        {
            // Conver the original password to bytes; then create the hash
            md5 = MD5.Create();
            originalBytes = ASCIIEncoding.Default.GetBytes(originalPassword);
            encodedBytes = md5.ComputeHash(originalBytes);

            // Bytes to string
            return Regex.Replace(BitConverter.ToString(encodedBytes), "-", "").ToLower();
        }
        catch
        {
            return null;
        }
        finally
        {
            originalBytes = null;
            encodedBytes = null;
            md5 = null;
        }
    }

    public static string ToBase64ForUrl(string input)
    {
        StringBuilder result = new StringBuilder(input.TrimEnd('='));
        result.Replace('+', '-');
        result.Replace('/', '_');
        return result.ToString();
    }

    public static string FromBase64ForUrl(string input)
    {
        int padChars = (input.Length % 4) == 0 ? 0 : (4 - (input.Length % 4));
        StringBuilder result = new StringBuilder(input, input.Length + padChars);
        result.Append(String.Empty.PadRight(padChars, '='));
        result.Replace('-', '+');
        result.Replace('_', '/');
        return result.ToString();// Convert.FromBase64String(result.ToString());
    }

    // By Alhassan Try More Simple Methods
    //private static byte[] key = new byte[8] { 1, 2, 3, 4, 5, 6, 7, 8 };
    //private static byte[] iv = new byte[8] { 1, 2, 3, 4, 5, 6, 7, 8 };

    //public static string CryptMe(this string text)
    //{
    //    SymmetricAlgorithm algorithm = DES.Create();
    //    ICryptoTransform transform = algorithm.CreateEncryptor(key, iv);
    //    byte[] inputbuffer = Encoding.Unicode.GetBytes(text);
    //    byte[] outputBuffer = transform.TransformFinalBlock(inputbuffer, 0, inputbuffer.Length);
    //    return Convert.ToBase64String(outputBuffer);
    //}

    //public static string DecryptMe(this string text)
    //{
    //    SymmetricAlgorithm algorithm = DES.Create();
    //    ICryptoTransform transform = algorithm.CreateDecryptor(key, iv);
    //    byte[] inputbuffer = Convert.FromBase64String(text);
    //    byte[] outputBuffer = transform.TransformFinalBlock(inputbuffer, 0, inputbuffer.Length);
    //    return Encoding.Unicode.GetString(outputBuffer);
    //}

    [Obsolete("EncryptMe is plain Base64 encoding, not encryption. Use Encrypt() or Base64Encode().")]
    public static string EncryptMe(this string sData)
    {
        try
        {
            byte[] encData_byte = new byte[sData.Length];
            encData_byte = System.Text.Encoding.UTF8.GetBytes(sData);
            string encodedData = Convert.ToBase64String(encData_byte);
            return encodedData;
        }
        catch (Exception ex)
        {
            throw new
Exception("Error in base64Encode" + ex.Message);
        }
    }
    [Obsolete("DecryptMe is plain Base64 decoding, not decryption. Use Decrypt() or Base64Decode().")]
    public static string DecryptMe(this string sData)
    {
        System.Text.UTF8Encoding encoder = new System.Text.UTF8Encoding();
        System.Text.Decoder utf8Decode = encoder.GetDecoder();
        byte[] todecode_byte = Convert.FromBase64String(sData);
        int charCount = utf8Decode.GetCharCount(todecode_byte, 0, todecode_byte.Length);
        char[] decoded_char = new char[charCount];
        utf8Decode.GetChars(todecode_byte, 0, todecode_byte.Length, decoded_char, 0);
        string result = new string(decoded_char);
        return result;
    }

    public static string Base64Encode(string plainText)
    {
        var plainTextBytes = System.Text.Encoding.UTF8.GetBytes(plainText);
        return System.Convert.ToBase64String(plainTextBytes);
    }

    public static string Base64Decode(string base64EncodedData)
    {
        var base64EncodedBytes = System.Convert.FromBase64String(base64EncodedData);
        return System.Text.Encoding.UTF8.GetString(base64EncodedBytes);
    }

    public static string Encrypt2(string plainText) => Encrypt(plainText);


    public static string Decrypt2(string cipherText)
    {
        ArgumentNullException.ThrowIfNull(cipherText);
        if (cipherText.StartsWith(V2Prefix, StringComparison.Ordinal))
        {
            return Decrypt(cipherText);
        }

        byte[] salt = Encoding.ASCII.GetBytes(Secret.Length.ToString());
#pragma warning disable SYSLIB0041
        using var secretKey = new PasswordDeriveBytes(Secret, salt);
#pragma warning restore SYSLIB0041

        using Aes aes = Aes.Create();
        aes.Key = secretKey.GetBytes(16);
        aes.IV = secretKey.GetBytes(16);

        using var decryptor = aes.CreateDecryptor(aes.Key, aes.IV);
        using var ms = new MemoryStream(Convert.FromBase64String(cipherText));
        using var cs = new CryptoStream(ms, decryptor, CryptoStreamMode.Read);
        using var sr = new StreamReader(cs);
        return sr.ReadToEnd();
    }


}
