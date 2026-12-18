using GeneralZip;
using GeneralZip.Cryptography;
using ZipApi = GeneralZip.GeneralZip;

namespace Center.Samples.Zip;

/// <summary>ZIP encryption and 7z header protection. See GeneralZip/docs/CRYPTO-SPEC.md.</summary>
[SampleCode("Zip/EncryptionSample.cs")]
public sealed class EncryptionSample() : ZipSample("encryption", 3)
{
    public Func<int, CancellationToken, string?>? AskPassword { get; set; }

    public override async Task ExecuteAsync(SampleContext context)
    {
        var assets = Prepare(context);
        if ((UseHeader && !SevenZip) || (!UsePassword && !Native))
            throw new NotSupportedException(Language.Read("zip.flow.unavailable"));
        var token = context.Token;
        var algorithm = Algorithm switch
        {
            0 => "WinZipAES256", 1 => "SM4-GM", 2 => "SM2-GM", 3 => "7Z",
            _ => throw new ArgumentOutOfRangeException(nameof(Algorithm))
        };
        var keys = UsePassword ? null : Sm2KeyPair.Generate();
        var path = Path.Combine(context.WorkPath, UseHeader ? "secret.7z" : "secret.zip");
        context.Steps.Report(new("zip.encryption.write", 0, Detail: algorithm));
        await ZipApi.CompressAsync(assets.TextFile, path, o =>
        {
            if (UseHeader) o.EncryptSevenZipHeader = EncryptHeader;
            else o.EncryptionAlgorithm = algorithm;
            if (keys != null) o.RecipientPublicKey = keys.PublicKeyHex;
            else o.Password = DemoPassword;
            o.Progress = new InlineProgress<ArchiveProgress>(p => Report(context, "zip.encryption.write", 0, 40, p));
        }, token);

        context.Step("zip.encryption.open", 40);
        var cancelled = false;
        void Subscribe(GeneralZipReader reader)
        {
            reader.PasswordRequired += (_, e) =>
            {
                token.ThrowIfCancellationRequested();
                context.Steps.Report(new("zip.encryption.ask", 45, Detail: $"{e.Scope} · {e.Attempt}", Highlight: true));
                var prompt = AskPassword ?? throw new InvalidOperationException(Language.Read("zip.encryption.noprompt"));
                var answer = prompt(e.Attempt, token);
                if (answer == null)
                {
                    cancelled = true;
                    e.Cancel = true;
                }
                else e.Password = answer;
            };
            reader.EntryProgress += (_, e) => Output.EntryPercent = e.Percent;
            reader.OverallProgress += (_, p) => Report(context, "zip.encryption.extract", 45, 50, p);
        }
        try
        {
            // An encrypted 7z header can request the password before Open returns.
            using var reader = GeneralZipReader.Open(path, o =>
            {
                o.MaxPasswordAttempts = 1;
                if (keys != null) o.Password = keys.PrivateKeyHex;
            }, Subscribe);
            Output.Detail = $"{algorithm} · {reader.Format.Name} · IsEncrypted={reader.IsEncrypted}";
            var destination = Path.Combine(context.WorkPath, "unlocked");
            var result = await reader.ExtractToDirectoryAsync(destination, cancellationToken: token);
            ShowResult(context, "zip.encryption.extract", result);
            context.VerifyFile(Path.Combine(destination, Path.GetFileName(assets.TextFile)), assets.TextFile);
            context.Step("zip.encryption.verified", 100);
        }
        catch (ArchiveException) when (cancelled)
        {
            throw new OperationCanceledException(Language.Read("shell.sample.cancelled"), token);
        }
        catch (InvalidPasswordException)
        {
            Output.Error = Language.Read("zip.encryption.wrong");
            throw;
        }
    }
}
