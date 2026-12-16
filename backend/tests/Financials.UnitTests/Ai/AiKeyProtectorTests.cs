using Financials.Infrastructure.Ai;
using Microsoft.AspNetCore.DataProtection;
using Shouldly;

namespace Financials.UnitTests.Ai;

public sealed class AiKeyProtectorTests : IDisposable
{
    private readonly string directory = Path.Combine(Path.GetTempPath(), $"keys-{Guid.NewGuid():N}");

    [Fact]
    public void Should_RoundTripAndHideTheKey_When_Protected()
    {
        var protector = Create();

        var stored = protector.Protect("sk-secret-key-1234");

        stored.ShouldNotContain("sk-secret-key-1234");
        protector.Unprotect(stored).ShouldBe("sk-secret-key-1234");
    }

    [Fact]
    public void Should_ReadWithAnotherInstance_When_SameKeyRing()
    {
        var stored = Create().Protect("sk-secret-key-1234");

        Create().Unprotect(stored).ShouldBe("sk-secret-key-1234");
    }

    [Fact]
    public void Should_ReturnNull_When_KeyRingIsLost()
    {
        var stored = Create().Protect("sk-secret-key-1234");
        Directory.Delete(directory, recursive: true);

        Create().Unprotect(stored).ShouldBeNull();
    }

    [Fact]
    public void Should_ReturnNull_When_TextIsNotProtectedData()
    {
        Create().Unprotect("not-protected").ShouldBeNull();
    }

    public void Dispose()
    {
        if (Directory.Exists(directory))
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    private AiKeyProtector Create() =>
        new(DataProtectionProvider.Create(new DirectoryInfo(directory), options => options.SetApplicationName("Financials-tests")));
}
