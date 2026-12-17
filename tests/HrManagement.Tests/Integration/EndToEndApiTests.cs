using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using FluentAssertions;
using HrManagement.Application.Common;
using HrManagement.Application.DTOs;
using HrManagement.Domain.Enums;

namespace HrManagement.Tests.Integration;

public sealed class EndToEndApiTests : IClassFixture<HrApiWebApplicationFactory>
{
    private readonly HrApiWebApplicationFactory _factory;

    public EndToEndApiTests(HrApiWebApplicationFactory factory)
    {
        _factory = factory;
        // Reset clock to Wednesday 09:00 Dhaka before each test
        _factory.Clock.SetCompanyLocal(new DateOnly(2026, 12, 9), new TimeOnly(9, 0));
    }

    [Fact]
    public async Task LoginFailure_ThenSuccess_AndMeEndpoint()
    {
        using var client = _factory.CreateClient();

        var failResp = await client.PostAsJsonAsync("/api/auth/login",
            new LoginRequest("employee@demo.local", "WrongPassword!"),
            HrApiWebApplicationFactory.JsonOptions);
        failResp.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        var auth = await _factory.LoginAsAsync(client, "employee@demo.local");
        auth.AccessToken.Should().NotBeNullOrWhiteSpace();
        auth.RefreshToken.Should().NotBeNullOrWhiteSpace();

        var meResp = await client.GetAsync("/api/auth/me");
        meResp.StatusCode.Should().Be(HttpStatusCode.OK);
        var me = await meResp.Content.ReadFromJsonAsync<UserInfoDto>(HrApiWebApplicationFactory.JsonOptions);
        me!.Email.Should().Be("employee@demo.local");
        me.Role.Should().Be(Role.Employee);
    }

    [Fact]
    public async Task RefreshRotation_AndReuseDetection_RevokesAllSessions()
    {
        using var client = _factory.CreateClient();
        var auth1 = await _factory.LoginAsAsync(client, "ops.manager@demo.local");

        // Rotate refresh token
        var refreshResp = await client.PostAsJsonAsync("/api/auth/refresh",
            new RefreshTokenRequest(auth1.RefreshToken),
            HrApiWebApplicationFactory.JsonOptions);
        refreshResp.StatusCode.Should().Be(HttpStatusCode.OK);
        var auth2 = (await refreshResp.Content.ReadFromJsonAsync<AuthResponse>(HrApiWebApplicationFactory.JsonOptions))!;
        auth2.RefreshToken.Should().NotBe(auth1.RefreshToken);

        // Reuse old refresh token -> 401 and revokes auth2's refresh token too
        var reuseResp = await client.PostAsJsonAsync("/api/auth/refresh",
            new RefreshTokenRequest(auth1.RefreshToken),
            HrApiWebApplicationFactory.JsonOptions);
        reuseResp.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        // Now auth2's refresh token must also be revoked
        var revokedResp = await client.PostAsJsonAsync("/api/auth/refresh",
            new RefreshTokenRequest(auth2.RefreshToken),
            HrApiWebApplicationFactory.JsonOptions);
        revokedResp.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task EmployeeGets403_OnEmployeesList()
    {
        using var client = _factory.CreateClient();
        await _factory.LoginAsAsync(client, "employee@demo.local");

        var resp = await client.GetAsync("/api/employees");
        resp.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task HrCreatesEmployee_AndCannotAssignAdminRole()
    {
        using var client = _factory.CreateClient();
        await _factory.LoginAsAsync(client, "hr@demo.local");

        var depts = (await client.GetFromJsonAsync<PagedResult<DepartmentDto>>("/api/departments", HrApiWebApplicationFactory.JsonOptions))!;
        var shifts = (await client.GetFromJsonAsync<PagedResult<ShiftDto>>("/api/shifts", HrApiWebApplicationFactory.JsonOptions))!;

        // HR cannot create Admin
        var forbiddenReq = new CreateEmployeeWithAccountRequest(
            "EMP998", "Test", "Admin", "test.admin998@demo.local", null,
            "Admin", depts.Items[0].Id, null, shifts.Items[0].Id, null,
            new DateOnly(2026, 12, 1), 80000, 10000, "Demo@12345", Role.Admin);

        var forbiddenResp = await client.PostAsJsonAsync("/api/employees", forbiddenReq, HrApiWebApplicationFactory.JsonOptions);
        forbiddenResp.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        // HR can create Employee
        var createReq = new CreateEmployeeWithAccountRequest(
            "EMP999", "Amina", "Begum", "amina.999@demo.local", null,
            "Analyst", depts.Items[0].Id, null, shifts.Items[0].Id, null,
            new DateOnly(2026, 12, 1), 50000, 5000, "Demo@12345", Role.Employee);

        var createResp = await client.PostAsJsonAsync("/api/employees", createReq, HrApiWebApplicationFactory.JsonOptions);
        createResp.StatusCode.Should().Be(HttpStatusCode.Created);
        var created = (await createResp.Content.ReadFromJsonAsync<EmployeeDto>(HrApiWebApplicationFactory.JsonOptions))!;
        created.EmployeeCode.Should().Be("EMP999");
        created.BaseSalary.Should().Be(50000m);
    }

    [Fact]
    public async Task CheckIn_ThenDuplicateCheckIn_Returns409()
    {
        using var client = _factory.CreateClient();
        await _factory.LoginAsAsync(client, "meher@demo.local");

        var first = await client.PostAsJsonAsync("/api/attendance/check-in",
            new CheckInRequest(null, null, "Morning"), HrApiWebApplicationFactory.JsonOptions);
        first.StatusCode.Should().Be(HttpStatusCode.OK);

        var second = await client.PostAsJsonAsync("/api/attendance/check-in",
            new CheckInRequest(null, null, "Duplicate"), HrApiWebApplicationFactory.JsonOptions);
        second.StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task LateCheckIn_IsFlagged_AndNotifiesManager()
    {
        using var client = _factory.CreateClient();
        // Set clock to 09:35 Dhaka time (past 09:00 + 15m grace) before logging in
        _factory.Clock.SetCompanyLocal(new DateOnly(2026, 12, 9), new TimeOnly(9, 35));
        await _factory.LoginAsAsync(client, "rakib@demo.local");

        var resp = await client.PostAsJsonAsync("/api/attendance/check-in",
            new CheckInRequest(null, null, "Traffic"), HrApiWebApplicationFactory.JsonOptions);
        resp.StatusCode.Should().Be(HttpStatusCode.OK);
        var record = (await resp.Content.ReadFromJsonAsync<AttendanceRecordDto>(HrApiWebApplicationFactory.JsonOptions))!;
        record.IsLate.Should().BeTrue();
        record.LateMinutes.Should().Be(35);
        record.Status.Should().Be(AttendanceStatus.Late);

        // Manager should have received a notification
        await _factory.LoginAsAsync(client, "manager@demo.local");
        var notifs = await client.GetFromJsonAsync<PagedResult<NotificationDto>>(
            "/api/notifications", HrApiWebApplicationFactory.JsonOptions);
        notifs!.Items.Should().Contain(n => n.Type == "LateCheckIn" && n.Message.Contains("Rakib"));
    }

    [Fact]
    public async Task FullLeaveFlow_RequestApproveDeductAndCancelRefund()
    {
        using var client = _factory.CreateClient();
        await _factory.LoginAsAsync(client, "tasnim@demo.local");

        var balancesBefore = (await client.GetFromJsonAsync<List<LeaveBalanceDto>>(
            "/api/leave/balances?year=2026", HrApiWebApplicationFactory.JsonOptions))!;
        var annualBefore = balancesBefore.First(b => b.LeaveTypeCode == "ANNUAL");

        // Request 2 future working days: Sun Dec 20 - Mon Dec 21, 2026
        var reqResp = await client.PostAsJsonAsync("/api/leave/requests",
            new CreateLeaveRequestDto(annualBefore.LeaveTypeId, new DateOnly(2026, 12, 20), new DateOnly(2026, 12, 21), false, "Family visit"),
            HrApiWebApplicationFactory.JsonOptions);
        reqResp.StatusCode.Should().Be(HttpStatusCode.Created);
        var created = (await reqResp.Content.ReadFromJsonAsync<LeaveRequestDto>(HrApiWebApplicationFactory.JsonOptions))!;
        created.TotalDays.Should().Be(2m);

        // Manager approves
        await _factory.LoginAsAsync(client, "manager@demo.local");
        var approveResp = await client.PostAsJsonAsync($"/api/leave/requests/{created.Id}/review",
            new ReviewLeaveRequestDto(true, "Approved"), HrApiWebApplicationFactory.JsonOptions);
        approveResp.StatusCode.Should().Be(HttpStatusCode.OK);

        // Check balance deducted
        await _factory.LoginAsAsync(client, "tasnim@demo.local");
        var balancesAfterApprove = (await client.GetFromJsonAsync<List<LeaveBalanceDto>>(
            "/api/leave/balances?year=2026", HrApiWebApplicationFactory.JsonOptions))!;
        var annualAfterApprove = balancesAfterApprove.First(b => b.LeaveTypeCode == "ANNUAL");
        annualAfterApprove.UsedDays.Should().Be(annualBefore.UsedDays + 2m);

        // Cancel approved future leave -> refunds balance
        var cancelResp = await client.PostAsync($"/api/leave/requests/{created.Id}/cancel", null);
        cancelResp.StatusCode.Should().Be(HttpStatusCode.OK);

        var balancesAfterCancel = (await client.GetFromJsonAsync<List<LeaveBalanceDto>>(
            "/api/leave/balances?year=2026", HrApiWebApplicationFactory.JsonOptions))!;
        var annualAfterCancel = balancesAfterCancel.First(b => b.LeaveTypeCode == "ANNUAL");
        annualAfterCancel.UsedDays.Should().Be(annualBefore.UsedDays);
    }

    [Fact]
    public async Task PayrollFlow_GenerateFinalizeAndDownloadPdf()
    {
        using var client = _factory.CreateClient();
        await _factory.LoginAsAsync(client, "hr@demo.local");

        // Generate payroll for November 2026 (already ended as of Dec 9, 2026)
        var genResp = await client.PostAsJsonAsync("/api/payroll/runs",
            new GeneratePayrollRequest(2026, 11), HrApiWebApplicationFactory.JsonOptions);
        genResp.StatusCode.Should().Be(HttpStatusCode.OK);
        var run = (await genResp.Content.ReadFromJsonAsync<PayrollRunDto>(HrApiWebApplicationFactory.JsonOptions))!;
        run.Status.Should().Be(PayrollRunStatus.Draft);
        run.PayslipCount.Should().BeGreaterThanOrEqualTo(12);

        // Employee cannot see draft payslips
        await _factory.LoginAsAsync(client, "employee@demo.local");
        var draftSlips = (await client.GetFromJsonAsync<PagedResult<PayslipDto>>(
            "/api/payroll/payslips?year=2026&month=11", HrApiWebApplicationFactory.JsonOptions))!;
        draftSlips.Items.Should().BeEmpty();

        // HR finalizes
        await _factory.LoginAsAsync(client, "hr@demo.local");
        var finResp = await client.PostAsync($"/api/payroll/runs/{run.Id}/finalize", null);
        finResp.StatusCode.Should().Be(HttpStatusCode.OK);
        var finalized = (await finResp.Content.ReadFromJsonAsync<PayrollRunDto>(HrApiWebApplicationFactory.JsonOptions))!;
        finalized.Status.Should().Be(PayrollRunStatus.Finalized);

        // Employee can now see finalized payslip and download PDF
        await _factory.LoginAsAsync(client, "employee@demo.local");
        var finalSlips = (await client.GetFromJsonAsync<PagedResult<PayslipDto>>(
            "/api/payroll/payslips?year=2026&month=11", HrApiWebApplicationFactory.JsonOptions))!;
        finalSlips.Items.Should().ContainSingle();

        var pdfResp = await client.GetAsync($"/api/payroll/payslips/{finalSlips.Items[0].Id}/pdf");
        pdfResp.StatusCode.Should().Be(HttpStatusCode.OK);
        pdfResp.Content.Headers.ContentType!.MediaType.Should().Be("application/pdf");
        var pdfBytes = await pdfResp.Content.ReadAsByteArrayAsync();
        pdfBytes.Length.Should().BeGreaterThan(500);
    }

    [Fact]
    public async Task AuditLogs_AccessibleOnlyByAdmin()
    {
        using var client = _factory.CreateClient();

        await _factory.LoginAsAsync(client, "employee@demo.local");
        (await client.GetAsync("/api/audit-logs")).StatusCode.Should().Be(HttpStatusCode.Forbidden);

        await _factory.LoginAsAsync(client, "hr@demo.local");
        (await client.GetAsync("/api/audit-logs")).StatusCode.Should().Be(HttpStatusCode.Forbidden);

        await _factory.LoginAsAsync(client, "admin@demo.local");
        var resp = await client.GetAsync("/api/audit-logs");
        resp.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Reports_DashboardAndExcelExport_Work()
    {
        using var client = _factory.CreateClient();
        await _factory.LoginAsAsync(client, "hr@demo.local");

        var dash = await client.GetFromJsonAsync<DashboardReportDto>("/api/reports/dashboard", HrApiWebApplicationFactory.JsonOptions);
        dash.Should().NotBeNull();
        dash!.Headcount.Should().BeGreaterThanOrEqualTo(12);
        dash.SevenDayTrend.Should().HaveCount(7);

        var excelResp = await client.GetAsync("/api/reports/attendance/monthly/export?year=2026&month=11");
        excelResp.StatusCode.Should().Be(HttpStatusCode.OK);
        excelResp.Content.Headers.ContentType!.MediaType.Should().Be("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet");
    }
}
