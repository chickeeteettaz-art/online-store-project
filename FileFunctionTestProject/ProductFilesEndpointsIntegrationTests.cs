using FileUploadFunction.Functions;
using FileUploadFunction.Models;
using FileUploadFunction.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Xunit;

namespace FileFunctionTestProject;

public sealed class ProductFilesEndpointsIntegrationTests
{
    [Fact]
    public async Task FileLifecycle_UploadListDownloadAndDelete_UsesEndpointContractEndToEnd()
    {
        var service = new InMemoryFileService();
        var endpoint = new ProductFilesEndpoints(service);
        var uploadRequest = CreateUploadRequest("product-image.txt", "image bytes");

        var uploadResult = await endpoint.Upload(uploadRequest);
        var uploadResponse = Assert.IsType<OkObjectResult>(uploadResult);
        Assert.NotNull(uploadResponse.Value);

        var listResult = await endpoint.GetFiles(new DefaultHttpContext().Request);
        var listResponse = Assert.IsType<OkObjectResult>(listResult);
        var files = Assert.IsType<List<ProductFile>>(listResponse.Value);
        var listedFile = Assert.Single(files);
        Assert.Equal("product-image.txt", listedFile.FileName);
        Assert.Equal("image bytes"u8.Length, listedFile.FileSize);

        var downloadResult = await endpoint.Download(CreateQueryRequest("product-image.txt"));
        var downloadResponse = Assert.IsType<FileStreamResult>(downloadResult);
        Assert.Equal("product-image.txt", downloadResponse.FileDownloadName);
        using var downloadedContent = new StreamReader(downloadResponse.FileStream);
        Assert.Equal("image bytes", await downloadedContent.ReadToEndAsync());

        var deleteResult = await endpoint.Delete(CreateQueryRequest("product-image.txt"));
        Assert.IsType<OkResult>(deleteResult);

        var emptyListResult = await endpoint.GetFiles(new DefaultHttpContext().Request);
        var emptyListResponse = Assert.IsType<OkObjectResult>(emptyListResult);
        Assert.Empty(Assert.IsType<List<ProductFile>>(emptyListResponse.Value));
    }

    private static HttpRequest CreateUploadRequest(string fileName, string contents)
    {
        var context = new DefaultHttpContext();
        var contentBytes = System.Text.Encoding.UTF8.GetBytes(contents);
        var file = new FormFile(new MemoryStream(contentBytes), 0, contentBytes.Length, "file", fileName);
        context.Request.ContentType = "multipart/form-data; boundary=test";
        context.Request.Form = new FormCollection([], new FormFileCollection { file });
        return context.Request;
    }

    private static HttpRequest CreateQueryRequest(string fileName)
    {
        var context = new DefaultHttpContext();
        context.Request.QueryString = new QueryString($"?fileName={Uri.EscapeDataString(fileName)}");
        return context.Request;
    }

    private sealed class InMemoryFileService : IFileUploadServiceFunction
    {
        private readonly Dictionary<string, byte[]> _files = [];

        public async Task UploadFileAsync(IFormFile file)
        {
            await using var stream = file.OpenReadStream();
            using var memoryStream = new MemoryStream();
            await stream.CopyToAsync(memoryStream);
            _files[file.FileName] = memoryStream.ToArray();
        }

        public Task<List<ProductFile>> GetFilesAsync()
        {
            var files = _files.Select(file => new ProductFile
            {
                FileName = file.Key,
                FileSize = file.Value.LongLength
            }).ToList();
            return Task.FromResult(files);
        }

        public Task<Stream> DownloadFileAsync(string fileName)
        {
            if (!_files.TryGetValue(fileName, out var contents))
                throw new FileNotFoundException(fileName);

            Stream stream = new MemoryStream(contents, writable: false);
            return Task.FromResult(stream);
        }

        public Task DeleteFileAsync(string fileName)
        {
            _files.Remove(fileName);
            return Task.CompletedTask;
        }
    }
}
