using BLL.Services;
using DAL;
using Microsoft.EntityFrameworkCore;

namespace Tests;

public class ServiceTests : IDisposable
{
    private readonly TestDb t = new();
    public void Dispose() => t.Dispose();

    private StudentDto Dto(int version = 1, string name = "Chi", DateOnly? dob = null) =>
        new(name, dob ?? new DateOnly(2021, 5, 5), t.An.ClassRoomId, t.An.ParentId, null, null, version);

    [Fact]
    public async Task CreateStudent_SavesAndWritesAuditLog()
    {
        var (result, id) = await new SchoolService(t.Db, t.User).CreateStudentAsync(Dto());

        Assert.Equal(Result.Ok, result);
        Assert.True(await t.Db.AuditLogs.AnyAsync(l => l.TableName == "Students" && l.RecordId == id.ToString()));
    }

    [Fact]
    public async Task CreateStudent_FutureBirthday_IsInvalid()
    {
        var dto = Dto(dob: DateOnly.FromDateTime(DateTime.Today.AddDays(1)));
        var (result, _) = await new SchoolService(t.Db, t.User).CreateStudentAsync(dto);
        Assert.Equal(Result.Invalid, result);
    }

    [Fact]
    public async Task Teacher_SeesOnlyOwnClass()
    {
        t.User.Id = "teacher";
        var page = await new SchoolService(t.Db, t.User)
            .GetStudentsAsync(false, null, null, null, false, 1, 20);
        Assert.Equal(1, TestDb.Get<int>(page, "total"));
    }

    [Fact]
    public async Task UpdateStudent_OldVersion_IsConflict()
    {
        var service = new SchoolService(t.Db, t.User);
        Assert.Equal(Result.Ok, await service.UpdateStudentAsync(t.An.Id, Dto(1, "An mới")));
        Assert.Equal(Result.Conflict, await service.UpdateStudentAsync(t.An.Id, Dto(1, "An cũ")));
        Assert.Equal(2, t.An.Version);
    }

    [Fact]
    public async Task DeleteStudent_IsSoftDelete()
    {
        await new SchoolService(t.Db, t.User).DeleteStudentAsync(t.An.Id);

        Assert.False(await t.Db.Students.AnyAsync(s => s.Id == t.An.Id));
        Assert.True(await t.Db.Students.IgnoreQueryFilters().AnyAsync(s => s.Id == t.An.Id && s.IsDeleted));
    }

    [Fact]
    public async Task Class_DuplicateNameAndNonEmptyDelete_AreConflicts()
    {
        var service = new SchoolService(t.Db, t.User);
        var (result, _) = await service.SaveClassAsync(null, new ClassDto("Lớp A", null));
        Assert.Equal(Result.Conflict, result);
        Assert.Equal(Result.Conflict, await service.DeleteClassAsync(t.An.ClassRoomId));
    }

    [Fact]
    public async Task Attendance_SavingTwice_KeepsOneRecord()
    {
        t.User.Id = "teacher";
        var service = new AttendanceService(t.Db, t.User);
        var date = new DateOnly(2026, 12, 21);
        var dto = new AttendanceDto(t.An.ClassRoomId, date, [new(t.An.Id, AttendanceStatus.Absent, null)]);

        Assert.Equal(Result.Ok, await service.SaveAsync(false, dto));
        Assert.Equal(Result.Ok, await service.SaveAsync(false, dto));
        Assert.Equal(1, await t.Db.Attendances.CountAsync());
        Assert.NotNull(await service.SheetAsync(false, t.An.ClassRoomId, date));
        Assert.NotNull(await service.HistoryAsync(false, t.An.Id));
    }

    [Fact]
    public async Task Attendance_OtherClass_IsRejected()
    {
        t.User.Id = "teacher";
        var dto = new AttendanceDto(t.Binh.ClassRoomId, new DateOnly(2026, 12, 21), []);
        Assert.Equal(Result.NotFound, await new AttendanceService(t.Db, t.User).SaveAsync(false, dto));
    }

    [Fact]
    public async Task ApprovedLeave_MarksExcused()
    {
        var service = new AttendanceService(t.Db, t.User);
        var leave = new LeaveDto(t.An.Id, new DateOnly(2026, 12, 21), new DateOnly(2026, 12, 23), "Ốm");
        t.User.Id = "parent";
        Assert.Equal(Result.Ok, await service.CreateLeaveAsync(false, leave));
        Assert.Equal(Result.Conflict, await service.CreateLeaveAsync(false, leave));
        var id = (await t.Db.LeaveRequests.SingleAsync()).Id;

        t.User.Id = "teacher";
        Assert.Equal(Result.Ok, await service.DecideAsync(false, id, null));
        Assert.Equal(Result.Conflict, await service.DecideAsync(false, id, null));
        Assert.Equal(3, await t.Db.Attendances.CountAsync(a => a.Status == AttendanceStatus.Excused));
        Assert.NotNull(await service.LeavesAsync(false));
    }

    [Fact]
    public async Task Results_AverageIsCalculated_AndHiddenFromOthers()
    {
        t.User.Id = "teacher";
        var service = new ResultService(t.Db, t.User);
        await service.SaveAsync(false, new(t.An.Id, "2026-2027", "HK1", "Toán", 8, null));
        await service.SaveAsync(false, new(t.An.Id, "2026-2027", "HK1", "Văn", 9, null));

        var data = await service.ListAsync(false, t.An.Id, "2026-2027", "HK1");
        Assert.Equal(8.5m, TestDb.Get<decimal>(data!, "average"));
        t.User.Id = "other";
        Assert.Null(await service.ListAsync(false, t.An.Id, null, null));
    }

    [Fact]
    public async Task Parent_CanMessageTeacherOnly()
    {
        t.User.Id = "parent";
        var service = new MessageService(t.Db, t.User);
        Assert.Equal(Result.Ok, await service.SendAsync(false, new("teacher", "Chào cô")));
        Assert.Equal(Result.NotFound, await service.SendAsync(false, new("other", "Chào")));
        Assert.NotNull(await service.ThreadAsync(false, "teacher"));
        Assert.NotNull(await service.ContactsAsync(false));
    }

    [Fact]
    public async Task HealthNote_TeacherCanUpdateOwnClass()
    {
        t.User.Id = "teacher";
        var service = new HealthService(t.Db, t.User);
        Assert.Equal(Result.Ok, await service.UpdateAsync(false, t.An.Id, new("Dị ứng", "Cháo", 1)));
        Assert.Equal(Result.NotFound, await service.UpdateAsync(false, t.Binh.Id, new("x", "y", 1)));
    }

    [Fact]
    public async Task Dashboard_CountsStudents()
    {
        var service = new StatisticService(t.Db, t.User);
        Assert.Equal(2, TestDb.Get<int>(await service.DashboardAsync(true), "Students"));
        var day = new DateOnly(2026, 12, 21);
        Assert.NotNull(await service.AttendanceAsync(true, t.An.ClassRoomId, day, day));
        Assert.NotNull(await service.ResultsAsync(true, t.An.ClassRoomId, "2026-2027", "HK1"));
    }
}