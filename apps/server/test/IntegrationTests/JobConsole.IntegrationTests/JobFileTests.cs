namespace Metaspesa.JobConsole.IntegrationTests;

public class JobFileTests {
  [Fact]
  public void Read_RecognizesVersionedMigrationJob() {
    var file = new JobFile(Path.Combine(AppContext.BaseDirectory, "migrate.yaml"));
    JobDefinition job = file.Read();
    Assert.Equal("migrate", job.UseCase);
    Assert.Empty(job.Parameters.Children);
  }

  [Theory]
  [InlineData("version: 2\nuseCase: migrate\nparams: {}")]
  [InlineData("version: 1\nuseCase: ''\nparams: {}")]
  [InlineData("version: 1\nuseCase: migrate")]
  [InlineData("version: 1\nuseCase: migrate\nparams: []")]
  [InlineData("version: 1\nuseCase: migrate\nparams: {}\nparams: {}")]
  [InlineData("version: 1\nuseCase: migrate\nparams: {}\n---\n{}")]
  [InlineData("params: [")]
  public async Task Read_RejectsInvalidJob(string yaml) {
    string path = Path.GetTempFileName();
    try {
      await File.WriteAllTextAsync(path, yaml, TestContext.Current.CancellationToken);
      var file = new JobFile(path);
      Assert.Throws<InvalidDataException>(file.Read);
    } finally {
      File.Delete(path);
    }
  }
}