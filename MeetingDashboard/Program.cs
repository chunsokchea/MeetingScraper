using MeetingDashboard.Components;
using MeetingDashboard.Services;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

//string connectionString = builder.Configuration.GetConnectionString("DashboardDb")
//    ?? "Server=csc-lab;Database=GeneralTasks;User Id=sa;Password=@B05061990;TrustServerCertificate=True;Pooling=True;Connect Timeout=5;Command Timeout=15;";

string connectionString = builder.Configuration.GetConnectionString("DashboardDb")
    ?? throw new InvalidOperationException("Missing ConnectionStrings:DashboardDb");

builder.Services.AddSingleton(_ => new DashboardMeetingReader(connectionString));

// Required: register MeetingSyncNotifier before builder.Build()
builder.Services.AddSingleton<MeetingSyncNotifier>();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseHttpsRedirection();

app.UseAntiforgery();

app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();
