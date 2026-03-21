using Backend.Services;
using BCrypt.Net;

namespace Backend.Tests.Services;

public class BcryptPasswordHasherTests
{
    private readonly BcryptPasswordHasher _hasher = new();

    [Fact]
    public void Hash_ReturnsValueDifferentFromPlainText()
    {
        var plain = "MySecretPassword1!";

        var hash = _hasher.Hash(plain);

        Assert.NotEqual(plain, hash);
    }

    [Fact]
    public void Hash_TwoHashesOfSamePassword_AreNotEqual()
    {
        var plain = "MySecretPassword1!";

        var hash1 = _hasher.Hash(plain);
        var hash2 = _hasher.Hash(plain);

        Assert.NotEqual(hash1, hash2);
    }

    [Fact]
    public void Verify_CorrectPassword_ReturnsTrue()
    {
        var plain = "MySecretPassword1!";
        var hash = _hasher.Hash(plain);

        var result = _hasher.Verify(plain, hash);

        Assert.True(result);
    }

    [Fact]
    public void Verify_WrongPassword_ReturnsFalse()
    {
        var plain = "MySecretPassword1!";
        var hash = _hasher.Hash(plain);

        var result = _hasher.Verify("WrongPassword99!", hash);

        Assert.False(result);
    }

    [Fact]
    public void Verify_MalformedHash_ThrowsSaltParseException()
    {
        // BCrypt.Net-Next throws SaltParseException when the hash string does not
        // contain a valid BCrypt salt prefix. Callers of IPasswordHasher.Verify
        // are responsible for catching this exception (e.g., AuthController should
        // guard against stored hashes being corrupt/empty before calling Verify).
        Assert.Throws<SaltParseException>(
            () => _hasher.Verify("anyPassword", "not-a-valid-bcrypt-hash"));
    }
}
