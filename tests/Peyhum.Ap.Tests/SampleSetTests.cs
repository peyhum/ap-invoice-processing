using System.Text.Json;
using Peyhum.Ap.Approval;
using Peyhum.Ap.Core;
using Peyhum.Ap.Validation;

namespace Peyhum.Ap.Tests;

/// <summary>
/// Runs each sample's answer key through the checks and approval. If a rule change alters a
/// sample's decision, this fails, so the sample set and the code stay in step.
/// </summary>
public class SampleSetTests
{
    internal static readonly string SamplesFolder = Path.Combine(RepoRoot(), "samples");

    public static TheoryData<string> Samples()
    {
        var data = new TheoryData<string>();
        foreach (var file in Directory.GetFiles(SamplesFolder, "*.expected.json").Order())
        {
            data.Add(Path.GetFileName(file));
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(Samples))]
    public void Correct_reading_of_each_sample_reaches_its_expected_decision(string file)
    {
        var answer = JsonSerializer.Deserialize<Answer>(File.ReadAllText(Path.Combine(SamplesFolder, file)), JsonMasterData.SerializerOptions)!;
        var dataFolder = Path.Combine(SamplesFolder, "data");
        var validation = InvoiceValidator.Default(JsonMasterData.Load(dataFolder)).Validate(answer.Invoice);
        var router = new ApprovalRouter(ApprovalPolicy.Load(Path.Combine(dataFolder, "approval-policy.json")));

        var decision = router.Decide(answer.Invoice, validation.PurchaseOrder, validation.Findings);

        Assert.True(answer.ExpectedOutcome == decision.Outcome, $"{answer.Scenario}: got {decision.Outcome}. {decision.Reason}");
    }

    [Fact]
    public void Every_answer_key_has_its_pdf()
    {
        foreach (var file in Directory.GetFiles(SamplesFolder, "*.expected.json"))
        {
            Assert.True(File.Exists(file.Replace(".expected.json", ".pdf")), $"No PDF for {Path.GetFileName(file)}");
        }
    }

    private sealed record Answer(Invoice Invoice, ApprovalOutcome ExpectedOutcome, string Scenario);

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Peyhum.Ap.slnx"))) dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("Can't find the repo root (Peyhum.Ap.slnx).");
    }
}
