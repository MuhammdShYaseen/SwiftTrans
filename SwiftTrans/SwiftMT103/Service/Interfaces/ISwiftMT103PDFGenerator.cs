namespace SwiftTrans.SwiftMT103.Service.Interfaces
{
    public interface ISwiftMT103PDFGenerator
    {
        Task<string> GenerateAsync(string outputDirectory, string swiftMT103);
    }
}
