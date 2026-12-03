using Xunit;

namespace MobileBuyback.Tests.Contracts;

public class ContractTests
{
    /// <summary>Finds contracts/api-shapes.json by walking up from the test folder (or uses CONTRACT_FILE).</summary>
    private static string ContractPath()
    {
        var overridePath = Environment.GetEnvironmentVariable("CONTRACT_FILE");
        if (!string.IsNullOrEmpty(overridePath)) return overridePath;
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            var candidate = Path.Combine(dir.FullName, "contracts", "api-shapes.json");
            if (File.Exists(candidate) || Directory.Exists(Path.Combine(dir.FullName, "contracts"))) return candidate;
            dir = dir.Parent;
        }
        throw new FileNotFoundException("Could not find the contracts folder.");
    }

    [Fact]
    public void Every_dto_can_be_described()
    {
        var shapes = ContractShapes.Build();
        Assert.True(shapes.Count >= 30, "Too few contract entries: " + shapes.Count);
    }

    [Fact]
    public void The_saved_contract_matches_the_current_DTOs()
    {
        var path = ContractPath();
        var current = ContractShapes.ToJson(ContractShapes.Build());
        if (Environment.GetEnvironmentVariable("UPDATE_CONTRACTS") == "1") File.WriteAllText(path, current);
        Assert.True(File.Exists(path), "contracts/api-shapes.json is missing. Run the tests once with UPDATE_CONTRACTS=1.");
        Assert.True(File.ReadAllText(path).Replace("\r\n", "\n") == current,
            "A backend DTO changed. Run the tests with UPDATE_CONTRACTS=1, then run 'npm run check:contracts' in frontend/ and update the TypeScript interfaces.");
    }
}
