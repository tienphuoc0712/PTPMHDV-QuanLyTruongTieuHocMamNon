using System.Text;
using BLL.Services;

namespace Tests;

public class FileServiceTests : IDisposable
{
    private readonly TestDb t = new();
    public void Dispose() => t.Dispose();

    private static MemoryStream Csv(string row) => new(Encoding.UTF8.GetBytes(
        "Họ tên,Ngày sinh,Lớp,SĐT,Sức khỏe,Chế độ ăn\n" + row));

    [Fact]
    public async Task Export_ContainsStudent()
    {
        var service = new FileService(t.Db, t.User);
        var csv = Encoding.UTF8.GetString(await service.ExportAsync(true, true));
        Assert.Contains("Bình", csv);
        Assert.NotEmpty(await service.ExportAsync(true, false));
    }

    [Fact]
    public async Task Import_ValidRow_AddsStudent()
    {
        var result = await new FileService(t.Db, t.User)
            .ImportAsync(Csv("Bé Mới,01/02/2021,Lớp A,0900000001,,"), true);
        Assert.Equal(1, result.Imported);
    }

    [Fact]
    public async Task Import_UnknownClass_AddsNothing()
    {
        var result = await new FileService(t.Db, t.User)
            .ImportAsync(Csv("Bé Mới,01/02/2021,Lớp Z,0900000001,,"), true);
        Assert.Equal(0, result.Imported);
        Assert.NotEmpty(result.Errors);
    }

    [Fact]
    public async Task ReportCard_IsPdf()
    {
        var pdf = await new FileService(t.Db, t.User).ReportCardAsync(true, t.An.Id, "2026-2027", "HK1");
        Assert.Equal("%PDF", Encoding.ASCII.GetString(pdf!, 0, 4));
    }
}