namespace CineGloss.Core.Abstractions;

public interface ISecretStore
{
    string? Read(string key);
    void Write(string key, string secret);
    void Delete(string key);
}
