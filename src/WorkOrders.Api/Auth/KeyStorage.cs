using Microsoft.AspNetCore.DataProtection;

namespace WorkOrders.Api.Auth;

internal static class KeyStorage
{
    /// <summary>
    /// The login cookie and the antiforgery token are encrypted with the Data Protection keys.
    /// A container keeps them in memory by default, so every new container would log everyone out.
    /// With this setting they are files in a folder, which Compose puts on a volume.
    /// </summary>
    public static IServiceCollection AddKeyStorage(this IServiceCollection services, IConfiguration configuration)
    {
        var path = configuration["DataProtection:KeysPath"];
        if (!string.IsNullOrWhiteSpace(path))
        {
            // The name ties the keys to this app and not to the folder it is installed in.
            services.AddDataProtection()
                .SetApplicationName("WorkOrders")
                .PersistKeysToFileSystem(new DirectoryInfo(path));
        }

        return services;
    }
}
