using System.IO.Pipelines;
using System.Reflection;
using CoreSuite.Modules.Hr.Features.Employees.Import;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;

namespace CoreSuite.UnitTests;

/// <summary>
/// AC-54.19: the upload is never written to a temporary file. ASP.NET buffers a file part in memory up to
/// <see cref="FormOptions.MemoryBufferThreshold"/> and moves it to disk beyond it; this reads a body with the options the
/// controller declares and looks at the buffer the framework made.
/// </summary>
[Trait("AC", "AC-54.19")]
public class ImportUploadTests
{
    [Theory]
    [InlineData(nameof(EmployeeImportController.Preview))]
    [InlineData(nameof(EmployeeImportController.Import))]
    public async Task The_largest_accepted_request_stays_in_memory(string action)
    {
        var limits = typeof(EmployeeImportController).GetMethod(action)!.GetCustomAttribute<RequestFormLimitsAttribute>()!;
        var options = new FormOptions
        {
            MultipartBodyLengthLimit = limits.MultipartBodyLengthLimit,
            MemoryBufferThreshold = limits.MemoryBufferThreshold,
        };

        Assert.True(await StaysInMemoryAsync(options, (int)limits.MultipartBodyLengthLimit));
        // The control: with the framework's own threshold the same upload goes to disk, so this test can tell.
        Assert.False(await StaysInMemoryAsync(new FormOptions(), ImportLimits.MaxFileBytes));
    }

    private static async Task<bool> StaysInMemoryAsync(FormOptions options, int fileBytes)
    {
        using var content = new MultipartFormDataContent { { new ByteArrayContent(new byte[fileBytes]), "file", "a.xlsx" } };
        var context = new DefaultHttpContext();
        context.Request.ContentType = content.Headers.ContentType!.ToString();
        // Not seekable, as a server's request body is: a seekable one is referenced instead of buffered.
        context.Request.Body = PipeReader.Create(new MemoryStream(await content.ReadAsByteArrayAsync())).AsStream();
        var responses = new RecordingResponseFeature();
        context.Features.Set<IHttpResponseFeature>(responses);

        await new FormFeature(context.Request, options).ReadFormAsync(CancellationToken.None);

        // The buffer of the file part: the framework registers it on the response, to be disposed with the request.
        var inMemory = responses.Registered.OfType<FileBufferingReadStream>().Single().InMemory;
        await responses.DisposeRegisteredAsync();
        return inMemory;
    }

    private sealed class RecordingResponseFeature : HttpResponseFeature
    {
        private readonly List<object> _disposables = [];

        public IEnumerable<object> Registered => _disposables;

        public override void OnCompleted(Func<object, Task> callback, object state) => _disposables.Add(state);

        public async Task DisposeRegisteredAsync()
        {
            foreach (var disposable in _disposables.OfType<IAsyncDisposable>())
            {
                await disposable.DisposeAsync();
            }
        }
    }
}
