using System.IO;

namespace RQSapp.Persistence;

public static class AppPaths
{
    public static string DataFolder
    {
        get
        {
            string folder = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "RQSapp");

            Directory.CreateDirectory(folder);

            return folder;
        }
    }

    public static string DatabasePath =>
        Path.Combine(DataFolder, "Studies.db");
}