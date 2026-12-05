using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Logging.Abstractions;
using WebApp.Services;

namespace CentralPortal.Tests.Services;

public class EmailFailureLogTests : IDisposable
{
	private readonly string _root = Path.Combine(Path.GetTempPath(), "cp-tests-" + Guid.NewGuid().ToString("N"));
	private readonly EmailFailureLog _log;

	public EmailFailureLogTests()
	{
		Directory.CreateDirectory(_root);
		_log = new EmailFailureLog(new FakeEnv(_root), NullLogger<EmailFailureLog>.Instance);
	}

	public void Dispose()
	{
		if (Directory.Exists(_root))
			Directory.Delete(_root, recursive: true);
	}

	[Fact]
	public void Writes_the_error_and_its_causes_under_logs()
	{
		var ex = new InvalidOperationException("Send failed", new TimeoutException("Connect timed out"));

		_log.Record("Sign-in code", "parent@example.com", ex);

		var text = File.ReadAllText(Path.Combine(_root, "logs", "email-errors.log"));
		Assert.Contains("Sign-in code", text);
		Assert.Contains("System.InvalidOperationException: Send failed", text);
		Assert.Contains("caused by System.TimeoutException: Connect timed out", text);
	}

	[Fact]
	public void Recipient_address_is_masked()
	{
		_log.Record("Sign-in code", "parent@example.com", new Exception("x"));

		var text = File.ReadAllText(_log.FilePath);
		Assert.Contains("pa***@example.com", text);
		Assert.DoesNotContain("parent@example.com", text);
	}

	[Theory]
	[InlineData(null, "(none)")]
	[InlineData("", "(none)")]
	[InlineData("a@b.org", "a***@b.org")]
	[InlineData("no-at-sign", "***")]
	public void MaskEmail_handles_odd_input(string? input, string expected) =>
		Assert.Equal(expected, EmailFailureLog.MaskEmail(input));

	[Fact]
	public void Entries_are_appended()
	{
		_log.Record("Sign-in code", "a@b.org", new Exception("first"));
		_log.Record("Sign-in code", "a@b.org", new Exception("second"));

		var text = File.ReadAllText(_log.FilePath);
		Assert.Contains("first", text);
		Assert.Contains("second", text);
	}

	[Fact]
	public void Large_file_is_rolled_over()
	{
		Directory.CreateDirectory(Path.GetDirectoryName(_log.FilePath)!);
		File.WriteAllText(_log.FilePath, new string('x', (int)EmailFailureLog.MaxBytes + 1));

		_log.Record("Sign-in code", "a@b.org", new Exception("fresh"));

		Assert.True(File.Exists(Path.Combine(_root, "logs", "email-errors.old.log")));
		Assert.Contains("fresh", File.ReadAllText(_log.FilePath));
		Assert.True(new FileInfo(_log.FilePath).Length < 1024);
	}

	private sealed class FakeEnv(string root) : IWebHostEnvironment
	{
		public string WebRootPath { get; set; } = root;
		public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
		public string ApplicationName { get; set; } = "Tests";
		public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
		public string ContentRootPath { get; set; } = root;
		public string EnvironmentName { get; set; } = "Test";
	}
}
