using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace TaskFlow.IntegrationTests;

public class ApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private record IdDto(Guid Id);

    // ---------- helpers ----------

    private static async Task<Guid> CreateProjectAsync(HttpClient c)
    {
        var r = await c.PostAsJsonAsync("/api/projects", new { name = "Project" });
        r.EnsureSuccessStatusCode();
        return (await r.Content.ReadFromJsonAsync<IdDto>())!.Id;
    }

    private static async Task AddMemberAsync(HttpClient owner, Guid projectId, TestUser user, string role)
    {
        var r = await owner.PostAsJsonAsync($"/api/projects/{projectId}/members", new { email = user.Email, role });
        r.EnsureSuccessStatusCode();
    }

    private static async Task<Guid> CreateTaskAsync(HttpClient c, Guid projectId, string title = "Task")
    {
        var r = await c.PostAsJsonAsync($"/api/projects/{projectId}/tasks", new { title });
        r.EnsureSuccessStatusCode();
        return (await r.Content.ReadFromJsonAsync<IdDto>())!.Id;
    }

    private static async Task<List<string>> ColumnAsync(HttpClient c, Guid projectId, string status)
    {
        using var doc = JsonDocument.Parse(await c.GetStringAsync($"/api/projects/{projectId}/board"));
        return doc.RootElement.GetProperty("columns").EnumerateArray()
            .First(col => col.GetProperty("status").GetString() == status)
            .GetProperty("tasks").EnumerateArray()
            .Select(t => t.GetProperty("title").GetString()!).ToList();
    }

    // ---------- auth ----------

    [Fact]
    public async Task Me_WithoutToken_Returns401()
    {
        var r = await factory.CreateClient().GetAsync("/api/auth/me");
        Assert.Equal(HttpStatusCode.Unauthorized, r.StatusCode);
    }

    [Fact]
    public async Task Me_WithToken_ReturnsUser()
    {
        var user = await factory.CreateUserAsync("Alice");
        var r = await user.Client.GetAsync("/api/auth/me");
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        Assert.Contains(user.Email, await r.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Login_WrongPassword_Returns401()
    {
        var user = await factory.CreateUserAsync();
        var r = await factory.CreateClient().PostAsJsonAsync("/api/auth/login",
            new { email = user.Email, password = "WrongPassword1" });
        Assert.Equal(HttpStatusCode.Unauthorized, r.StatusCode);
    }

    [Fact]
    public async Task Register_WeakPassword_Returns400()
    {
        var r = await factory.CreateClient().PostAsJsonAsync("/api/auth/register",
            new { email = $"{Guid.NewGuid():N}@test.com", password = "short", displayName = "X" });
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
    }

    // ---------- projects ----------

    [Fact]
    public async Task Project_NonMember_Gets404()
    {
        var owner = await factory.CreateUserAsync();
        var outsider = await factory.CreateUserAsync();
        var pid = await CreateProjectAsync(owner.Client);

        var r = await outsider.Client.GetAsync($"/api/projects/{pid}");
        Assert.Equal(HttpStatusCode.NotFound, r.StatusCode);
    }

    [Fact]
    public async Task Project_Member_CannotUpdate_Gets403()
    {
        var owner = await factory.CreateUserAsync();
        var member = await factory.CreateUserAsync();
        var pid = await CreateProjectAsync(owner.Client);
        await AddMemberAsync(owner.Client, pid, member, "Member");

        var r = await member.Client.PutAsJsonAsync($"/api/projects/{pid}", new { name = "Hacked" });
        Assert.Equal(HttpStatusCode.Forbidden, r.StatusCode);
    }

    [Fact]
    public async Task Project_List_OnlyShowsOwnProjects()
    {
        var a = await factory.CreateUserAsync();
        var b = await factory.CreateUserAsync();
        var pid = await CreateProjectAsync(a.Client);

        var json = await b.Client.GetStringAsync("/api/projects");
        Assert.DoesNotContain(pid.ToString(), json);
    }

    // ---------- tasks and board ----------

    [Fact]
    public async Task Task_ViewerCannotCreate_Gets403()
    {
        var owner = await factory.CreateUserAsync();
        var viewer = await factory.CreateUserAsync();
        var pid = await CreateProjectAsync(owner.Client);
        await AddMemberAsync(owner.Client, pid, viewer, "Viewer");

        var r = await viewer.Client.PostAsJsonAsync($"/api/projects/{pid}/tasks", new { title = "Nope" });
        Assert.Equal(HttpStatusCode.Forbidden, r.StatusCode);
    }

    [Fact]
    public async Task Task_AssigneeMustBeProjectMember_Gets400()
    {
        var owner = await factory.CreateUserAsync();
        var outsider = await factory.CreateUserAsync();
        var pid = await CreateProjectAsync(owner.Client);

        var r = await owner.Client.PostAsJsonAsync($"/api/projects/{pid}/tasks",
            new { title = "T", assigneeId = outsider.Id });
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
    }

    [Fact]
    public async Task Task_Move_ReordersBoard_AndLogsActivity()
    {
        var owner = await factory.CreateUserAsync();
        var pid = await CreateProjectAsync(owner.Client);
        await CreateTaskAsync(owner.Client, pid, "A");
        var b = await CreateTaskAsync(owner.Client, pid, "B");

        Assert.Equal(new[] { "A", "B" }, await ColumnAsync(owner.Client, pid, "Todo"));

        var toTop = await owner.Client.PostAsJsonAsync($"/api/projects/{pid}/tasks/{b}/move",
            new { status = "Todo", index = 0 });
        Assert.Equal(HttpStatusCode.OK, toTop.StatusCode);
        Assert.Equal(new[] { "B", "A" }, await ColumnAsync(owner.Client, pid, "Todo"));

        var toProgress = await owner.Client.PostAsJsonAsync($"/api/projects/{pid}/tasks/{b}/move",
            new { status = "InProgress", index = 0 });
        Assert.True(toProgress.IsSuccessStatusCode, $"MOVE FAILED: {(int)toProgress.StatusCode} {await toProgress.Content.ReadAsStringAsync()}");
        var boardJson = await owner.Client.GetStringAsync($"/api/projects/{pid}/board");
        Assert.True((await ColumnAsync(owner.Client, pid, "InProgress")).SequenceEqual(new[] { "B" }), $"BOARD: {boardJson}");

        var activity = await owner.Client.GetStringAsync($"/api/projects/{pid}/tasks/{b}/activity");
        Assert.Contains("StatusChanged", activity);
    }

    [Fact]
    public async Task Task_MemberCannotDeleteOthersTask_Gets403()
    {
        var owner = await factory.CreateUserAsync();
        var member = await factory.CreateUserAsync();
        var pid = await CreateProjectAsync(owner.Client);
        await AddMemberAsync(owner.Client, pid, member, "Member");
        var tid = await CreateTaskAsync(owner.Client, pid);

        var r = await member.Client.DeleteAsync($"/api/projects/{pid}/tasks/{tid}");
        Assert.Equal(HttpStatusCode.Forbidden, r.StatusCode);
    }

    // ---------- labels and comments ----------

    [Fact]
    public async Task Label_DuplicateNameIgnoringCase_Gets400()
    {
        var owner = await factory.CreateUserAsync();
        var pid = await CreateProjectAsync(owner.Client);

        var first = await owner.Client.PostAsJsonAsync($"/api/projects/{pid}/labels", new { name = "backend" });
        var dupe = await owner.Client.PostAsJsonAsync($"/api/projects/{pid}/labels", new { name = "BACKEND" });

        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, dupe.StatusCode);
    }

    [Fact]
    public async Task Comment_OnlyAuthorOrAdminCanDelete()
    {
        var owner = await factory.CreateUserAsync();
        var sam = await factory.CreateUserAsync();
        var lee = await factory.CreateUserAsync();
        var pid = await CreateProjectAsync(owner.Client);
        await AddMemberAsync(owner.Client, pid, sam, "Member");
        await AddMemberAsync(owner.Client, pid, lee, "Member");
        var tid = await CreateTaskAsync(owner.Client, pid);

        var created = await sam.Client.PostAsJsonAsync($"/api/projects/{pid}/tasks/{tid}/comments", new { body = "hi" });
        var cid = (await created.Content.ReadFromJsonAsync<IdDto>())!.Id;
        var url = $"/api/projects/{pid}/tasks/{tid}/comments/{cid}";

        Assert.Equal(HttpStatusCode.Forbidden, (await lee.Client.DeleteAsync(url)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await owner.Client.DeleteAsync(url)).StatusCode);
    }

    [Fact]
    public async Task Task_Update_StatusChange_LogsActivity()
    {
        var owner = await factory.CreateUserAsync();
        var pid = await CreateProjectAsync(owner.Client);
        var tid = await CreateTaskAsync(owner.Client, pid, "Original");

        var put = await owner.Client.PutAsJsonAsync($"/api/projects/{pid}/tasks/{tid}",
            new { title = "Original", type = "Feature", priority = "High", status = "InProgress" });
        Assert.True(put.IsSuccessStatusCode, await put.Content.ReadAsStringAsync());

        var activity = await owner.Client.GetStringAsync($"/api/projects/{pid}/tasks/{tid}/activity");
        Assert.Contains("StatusChanged", activity);
        Assert.Contains("PriorityChanged", activity);
    }

    [Fact]
    public async Task Label_Assign_AttachesLabel_AndLogsActivity()
    {
        var owner = await factory.CreateUserAsync();
        var pid = await CreateProjectAsync(owner.Client);
        var tid = await CreateTaskAsync(owner.Client, pid);

        var created = await owner.Client.PostAsJsonAsync($"/api/projects/{pid}/labels", new { name = "backend" });
        var lid = (await created.Content.ReadFromJsonAsync<IdDto>())!.Id;

        var assign = await owner.Client.PutAsync($"/api/projects/{pid}/tasks/{tid}/labels/{lid}", null);
        Assert.True(assign.IsSuccessStatusCode, await assign.Content.ReadAsStringAsync());

        Assert.Contains("backend", await owner.Client.GetStringAsync($"/api/projects/{pid}/tasks/{tid}/labels"));
        Assert.Contains("LabelAdded", await owner.Client.GetStringAsync($"/api/projects/{pid}/tasks/{tid}/activity"));
    }
}
