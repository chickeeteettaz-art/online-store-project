using FileUploadFunction.Functions;
using FileUploadFunction.Models;
using FileUploadFunction.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Xunit;

namespace FileFunctionTestProject;

public sealed class ProductFilesEndpointsUnitTests
{
    [Fact]
    public async Task Upload_WhenRequestHasNoFormFile_ReturnsBadRequestAndDoesNotCallService()
    {
        var service = new RecordingFileService();
        var endpoint = new ProductFilesEndpoints(service);
        var request = new DefaultHttpContext().Request;

        var result = await endpoint.Upload(request);

        var badRequest = Assert.IsType<BadRequestObjectResult>(result);
        Assert.Equal("No file stream provided.", badRequest.Value);
        Assert.Null(service.UploadedFile);
    }

    [Fact]
    public async Task Upload_WhenRequestContainsFile_UploadsFirstFileAndReturnsSuccess()
    {
        var service = new RecordingFileService();
        var endpoint = new ProductFilesEndpoints(service);
        var request = CreateRequestWithFile("catalog.txt", "catalog contents");

        var result = await endpoint.Upload(request);

        Assert.IsType<OkObjectResult>(result);
        Assert.Same(request.Form.Files[0], service.UploadedFile);
    }

    [Fact]
    public async Task GetFiles_ReturnsFilesFromService()
    {
        var files = new List<ProductFile> { new() { FileName = "catalog.txt", FileSize = 16 } };
        var service = new RecordingFileService { Files = files };
        var endpoint = new ProductFilesEndpoints(service);

        var result = await endpoint.GetFiles(new DefaultHttpContext().Request);

        var response = Assert.IsType<OkObjectResult>(result);
        Assert.Same(files, response.Value);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Download_WhenFileNameIsMissing_ReturnsBadRequest(string? fileName)
    {
        var service = new RecordingFileService();
        var endpoint = new ProductFilesEndpoints(service);
        var request = CreateRequestWithQuery(fileName);

        var result = await endpoint.Download(request);

        var badRequest = Assert.IsType<BadRequestObjectResult>(result);
        Assert.Equal("Parameter 'fileName' is required.", badRequest.Value);
        Assert.Null(service.DownloadedFileName);
    }

    [Fact]
    public async Task Download_WhenFileExists_ReturnsFileStreamWithDownloadName()
    {
        var stream = new MemoryStream("file contents"u8.ToArray());
        var service = new RecordingFileService { DownloadStream = stream };
        var endpoint = new ProductFilesEndpoints(service);
        var request = CreateRequestWithQuery("catalog.txt");

        var result = await endpoint.Download(request);

        var file = Assert.IsType<FileStreamResult>(result);
        Assert.Same(stream, file.FileStream);
        Assert.Equal("application/octet-stream", file.ContentType);
        Assert.Equal("catalog.txt", file.FileDownloadName);
        Assert.Equal("catalog.txt", service.DownloadedFileName);
    }

    [Fact]
    public async Task Download_WhenServiceReportsMissingFile_ReturnsNotFound()
    {
        var service = new RecordingFileService { DownloadException = new FileNotFoundException() };
        var endpoint = new ProductFilesEndpoints(service);

        var result = await endpoint.Download(CreateRequestWithQuery("missing.txt"));

        var notFound = Assert.IsType<NotFoundObjectResult>(result);
        Assert.Equal("File 'missing.txt' not found.", notFound.Value);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Delete_WhenFileNameIsMissing_ReturnsBadRequest(string? fileName)
    {
        var service = new RecordingFileService();
        var endpoint = new ProductFilesEndpoints(service);

        var result = await endpoint.Delete(CreateRequestWithQuery(fileName));

        var badRequest = Assert.IsType<BadRequestObjectResult>(result);
        Assert.Equal("Parameter 'fileName' is required.", badRequest.Value);
        Assert.Null(service.DeletedFileName);
    }

    [Fact]
    public async Task Delete_WhenFileNameIsProvided_DeletesFileAndReturnsSuccess()
    {
        var service = new RecordingFileService();
        var endpoint = new ProductFilesEndpoints(service);

        var result = await endpoint.Delete(CreateRequestWithQuery("catalog.txt"));

        Assert.IsType<OkResult>(result);
        Assert.Equal("catalog.txt", service.DeletedFileName);
    }

    private static HttpRequest CreateRequestWithFile(string fileName, string contents)
    {
        var context = new DefaultHttpContext();
        var file = new FormFile(new MemoryStream(System.Text.Encoding.UTF8.GetBytes(contents)), 0, contents.Length, "file", fileName);
        context.Request.ContentType = "multipart/form-data; boundary=test";
        context.Request.Form = new FormCollection([], new FormFileCollection { file });
        return context.Request;
    }

    private static HttpRequest CreateRequestWithQuery(string? fileName)
    {
        var context = new DefaultHttpContext();
        context.Request.QueryString = new QueryString(fileName is null ? "" : $"?fileName={Uri.EscapeDataString(fileName)}");
        return context.Request;
    }

    private sealed class RecordingFileService : IFileUploadServiceFunction
    {
        public IFormFile? UploadedFile { get; private set; }
        public string? DownloadedFileName { get; private set; }
        public string? DeletedFileName { get; private set; }
        public List<ProductFile> Files { get; init; } = [];
        public Stream DownloadStream { get; init; } = new MemoryStream();
        public Exception? DownloadException { get; init; }

        public Task UploadFileAsync(IFormFile file)
        {
            UploadedFile = file;
            return Task.CompletedTask;
        }

        public Task<List<ProductFile>> GetFilesAsync() => Task.FromResult(Files);

        public Task<Stream> DownloadFileAsync(string fileName)
        {
            DownloadedFileName = fileName;
            if (DownloadException is not null)
                throw DownloadException;

            return Task.FromResult(DownloadStream);
        }

        public Task DeleteFileAsync(string fileName)
        {
            DeletedFileName = fileName;
            return Task.CompletedTask;
        }
    }
}
