using Jamm.Core.Building;

namespace Jamm.Core.Tests;

public sealed class CatalogSaveRewriteTests
{
    [Fact]
    public void RewritesExtraKeysWithoutChangingNestedValueExpressions()
    {
        const string input = "ini_write_real(\"Catalog\", \"extra\" + string(i) + string(j), nested(\"Catalog\", \"extra\" + string(i) + string(j)));";
        string result = CatalogRuntime.RewriteSave(input);
        Assert.Equal("ini_write_real(\"JAMM_Catalog\", \"extra:\" + object_get_name(object[i, j]), nested(\"Catalog\", \"extra\" + string(i) + string(j)));", result);
    }

    [Fact]
    public void RewritesReadsAlongsideAlreadyMigratedCalls()
    {
        const string input = "ini_read_real(\"Catalog\", \"bonus\"+string(i)+string(j), nested(1, 2)); ini_read_real(\"JAMM_Catalog\", key, 0);";
        Assert.Equal("jamm_catalog_read(\"bonus\", i, j, nested(1, 2)); ini_read_real(\"JAMM_Catalog\", key, 0);", CatalogRuntime.RewriteSave(input));
    }

    [Fact]
    public void RejectsUnsupportedKeyWithLineAndCall()
    {
        var error = Assert.Throws<InvalidDataException>(() => CatalogRuntime.RewriteSave("\nini_read_real(\"Catalog\", key, 0);"));
        Assert.Contains("line 2", error.Message);
        Assert.Contains("ini_read_real", error.Message);
    }

    [Fact]
    public void AcceptsOtherIndexNamesAndKeepsFixedKeys()
    {
        const string input = "ini_write_real(\"Catalog\", \"ac\" + string(row) + string(col), v[row, col]); ini_write_real(\"Catalog\", \"total\", 3);";
        Assert.Equal("ini_write_real(\"JAMM_Catalog\", \"ac:\" + object_get_name(object[row, col]), v[row, col]); ini_write_real(\"Catalog\", \"total\", 3);", CatalogRuntime.RewriteSave(input));
    }
}
