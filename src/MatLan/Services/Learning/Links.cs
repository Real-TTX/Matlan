namespace MatLan.Services.Learning;

/// <summary>The addresses as they are given out: the public address of the installation (<c>MAT_PUBLIC_URL</c>, else the stored one) or the one of the request.</summary>
public static class Links
{
    /// <summary>The base address (<c>https://lan.example.com</c>, no slash at the end).</summary>
    public static async Task<string> BaseAsync(InstanceService instance, HttpRequest request)
    {
        var (_, publicUrl) = await instance.SettingsAsync();
        return publicUrl ?? $"{request.Scheme}://{request.Host}{request.PathBase}";
    }

    /// <summary>The link of a list (<c>/d/&lt;token&gt;</c>).</summary>
    public static async Task<string> DeckAsync(InstanceService instance, HttpRequest request, Guid token) => $"{await BaseAsync(instance, request)}/d/{token}";
}
