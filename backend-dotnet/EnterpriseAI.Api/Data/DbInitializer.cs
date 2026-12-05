using EnterpriseAI.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace EnterpriseAI.Api.Data;

public static class DbInitializer
{
    public static async Task SeedAsync(AppDbContext db)
    {
        await db.Database.EnsureCreatedAsync();

        if (!await db.Users.AnyAsync())
        {
            var passwordHash = BCrypt.Net.BCrypt.HashPassword("Password123!");
            var admin = new AppUser
            {
                Id = Guid.Parse("11111111-1111-1111-1111-111111111111"),
                FullName = "Aria Vance",
                Email = "admin@enterprise.ai",
                PasswordHash = passwordHash,
                Role = "Admin",
                Department = "IT"
            };
            var agent = new AppUser
            {
                Id = Guid.Parse("22222222-2222-2222-2222-222222222222"),
                FullName = "Marcus Chen",
                Email = "agent@enterprise.ai",
                PasswordHash = passwordHash,
                Role = "SupportAgent",
                Department = "IT"
            };
            var employee = new AppUser
            {
                Id = Guid.Parse("33333333-3333-3333-3333-333333333333"),
                FullName = "Priya Sharma",
                Email = "employee@enterprise.ai",
                PasswordHash = passwordHash,
                Role = "Employee",
                Department = "Engineering"
            };
            var financeEmp = new AppUser
            {
                Id = Guid.Parse("44444444-4444-4444-4444-444444444444"),
                FullName = "Liam O'Connor",
                Email = "liam@enterprise.ai",
                PasswordHash = passwordHash,
                Role = "Employee",
                Department = "Finance"
            };

            db.Users.AddRange(admin, agent, employee, financeEmp);
            await db.SaveChangesAsync();

            var now = DateTime.UtcNow;
            var tickets = new List<Ticket>
            {
                new()
                {
                    TicketCode = "TKT-1001",
                    Title = "Cisco AnyConnect VPN authentication timeout on macOS",
                    Description = "Every morning AnyConnect fails with authentication timeout even after tapping Okta push.",
                    Category = "IT & Network",
                    Priority = "High",
                    Status = "Resolved",
                    Department = "Engineering",
                    RequesterId = employee.Id,
                    AssignedToId = agent.Id,
                    AiSummary = "[IT & Network] AnyConnect VPN MFA push authentication timing out on macOS.",
                    RecommendedSolution = "Verify Okta Verify device clock is set to Automatic and restart AnyConnect VPN agent.",
                    ResolutionNotes = "Synced Okta Verify clock to Automatic and switched gateway to vpn-us.enterprisecorp.internal.",
                    CreatedAt = now.AddDays(-6),
                    UpdatedAt = now.AddDays(-5),
                    ResolvedAt = now.AddDays(-5).AddHours(3)
                },
                new()
                {
                    TicketCode = "TKT-1002",
                    Title = "Connected to VPN but Jira and internal apps fail to load",
                    Description = "VPN says connected, however Confluence and Jira spin indefinitely on corporate laptop.",
                    Category = "IT & Network",
                    Priority = "High",
                    Status = "Resolved",
                    Department = "Engineering",
                    RequesterId = employee.Id,
                    AssignedToId = agent.Id,
                    AiSummary = "[IT & Network] Split-tunnel DNS routing failure while connected to corporate VPN.",
                    RecommendedSolution = "Disable personal VPNs (Cloudflare WARP/NordVPN) and run ipconfig /flushdns.",
                    ResolutionNotes = "Disabled conflicting browser proxy & flushed DNS cache; internal 10.x routes restored.",
                    CreatedAt = now.AddDays(-5),
                    UpdatedAt = now.AddDays(-4),
                    ResolvedAt = now.AddDays(-4).AddHours(2)
                },
                new()
                {
                    TicketCode = "TKT-1003",
                    Title = "Need Figma Organization Editor license for Q3 product sprint",
                    Description = "Requesting Figma Editor seat for design handoff on the mobile onboarding initiative.",
                    Category = "Access & Software",
                    Priority = "Medium",
                    Status = "Resolved",
                    Department = "Product",
                    RequesterId = employee.Id,
                    AssignedToId = agent.Id,
                    AiSummary = "[Access & Software] Paid Figma Editor seat request for Q3 sprint.",
                    RecommendedSolution = "Obtain manager approval and assign Okta Figma-Editor group.",
                    ResolutionNotes = "Manager approved in comments; provisioned Figma Editor via Okta within 4h.",
                    CreatedAt = now.AddDays(-4),
                    UpdatedAt = now.AddDays(-4).AddHours(4),
                    ResolvedAt = now.AddDays(-4).AddHours(4)
                },
                new()
                {
                    TicketCode = "TKT-1004",
                    Title = "Overtime hours missing from monthly payslip deposit",
                    Description = "My October 28 salary deposit did not include 12 approved weekend release overtime hours.",
                    Category = "Payroll & Finance",
                    Priority = "High",
                    Status = "Resolved",
                    Department = "Finance",
                    RequesterId = financeEmp.Id,
                    AssignedToId = admin.Id,
                    AiSummary = "[Payroll & Finance] Missing overtime payout on October 28 payroll run.",
                    RecommendedSolution = "Cross-check Workday overtime ID and schedule Friday off-cycle payroll adjustment.",
                    ResolutionNotes = "Verified OT-8841 in Workday; scheduled Friday off-cycle adjustment batch.",
                    CreatedAt = now.AddDays(-3),
                    UpdatedAt = now.AddDays(-2),
                    ResolvedAt = now.AddDays(-2).AddHours(6)
                },
                new()
                {
                    TicketCode = "TKT-1005",
                    Title = "Clarification on casual leave carry-forward and consecutive limit",
                    Description = "Can I take 5 consecutive casual leaves in December or carry remaining days to January?",
                    Category = "HR & Leave",
                    Priority = "Low",
                    Status = "Resolved",
                    Department = "Engineering",
                    RequesterId = employee.Id,
                    AssignedToId = agent.Id,
                    AiSummary = "[HR & Leave] Employee policy question regarding Casual Leave limits and carry-forward.",
                    RecommendedSolution = "Reference HR-POL-2026-01 Section 2: max 3 consecutive days without director approval; no carry-forward.",
                    ResolutionNotes = "Shared HR-POL-2026-01 guidance and advised splitting with Earned Leave.",
                    CreatedAt = now.AddDays(-2),
                    UpdatedAt = now.AddDays(-2).AddHours(1),
                    ResolvedAt = now.AddDays(-2).AddHours(1)
                },
                new()
                {
                    TicketCode = "TKT-1006",
                    Title = "AWS IAM Identity Center staging role missing after team transfer",
                    Description = "Transferred from Platform to Payments squad yesterday and lost staging AWS SSO permissions.",
                    Category = "Access & Software",
                    Priority = "High",
                    Status = "InProgress",
                    Department = "Engineering",
                    RequesterId = employee.Id,
                    AssignedToId = agent.Id,
                    AiSummary = "[Access & Software] Broken AWS SSO staging role mapping following internal transfer.",
                    RecommendedSolution = "Verify Okta Payments-Eng group membership and re-sync AWS IAM Identity Center.",
                    CreatedAt = now.AddHours(-18),
                    UpdatedAt = now.AddHours(-6)
                },
                new()
                {
                    TicketCode = "TKT-1007",
                    Title = "Suspicious phishing email impersonating CFO wire request",
                    Description = "Received an external email spoofing CFO display name requesting urgent vendor wire transfer.",
                    Category = "Security",
                    Priority = "Critical",
                    Status = "Escalated",
                    Department = "Finance",
                    RequesterId = financeEmp.Id,
                    AssignedToId = admin.Id,
                    AiSummary = "[Security] Spear-phishing BEC attempt targeting Finance department.",
                    RecommendedSolution = "Escalate to SOC SEV-2 queue, quarantine sender domain, and purge from mailboxes.",
                    CreatedAt = now.AddHours(-5),
                    UpdatedAt = now.AddHours(-2)
                },
                new()
                {
                    TicketCode = "TKT-1008",
                    Title = "New MacBook Pro USB-C dock external monitor flickering",
                    Description = "Dual 4K displays flicker intermittently whenever connected via corporate Dell WD19 dock.",
                    Category = "Hardware",
                    Priority = "Medium",
                    Status = "Open",
                    Department = "Product",
                    RequesterId = employee.Id,
                    AiSummary = "[Hardware] Docking station display flicker on dual 4K setup.",
                    RecommendedSolution = "Update DisplayLink/dock firmware or issue replacement Thunderbolt 4 dock.",
                    CreatedAt = now.AddHours(-3),
                    UpdatedAt = now.AddHours(-3)
                }
            };
            db.Tickets.AddRange(tickets);

            db.KnowledgeDocuments.AddRange(
                new KnowledgeDocument
                {
                    DocumentKey = "doc-hr-leave",
                    FileName = "HR_Leave_and_Attendance_Policy.txt",
                    Department = "HR",
                    AccessLevel = "AllEmployees",
                    ChunksCount = 5,
                    UploadedById = admin.Id,
                    UploadedByName = admin.FullName
                },
                new KnowledgeDocument
                {
                    DocumentKey = "doc-it-vpn",
                    FileName = "IT_VPN_and_Remote_Access_Guide.txt",
                    Department = "IT",
                    AccessLevel = "AllEmployees",
                    ChunksCount = 4,
                    UploadedById = admin.Id,
                    UploadedByName = admin.FullName
                },
                new KnowledgeDocument
                {
                    DocumentKey = "doc-it-software",
                    FileName = "Software_Access_and_Licensing_SOP.txt",
                    Department = "IT",
                    AccessLevel = "AllEmployees",
                    ChunksCount = 3,
                    UploadedById = admin.Id,
                    UploadedByName = admin.FullName
                },
                new KnowledgeDocument
                {
                    DocumentKey = "doc-fin-payroll",
                    FileName = "Payroll_and_Expense_Reimbursement_Policy.txt",
                    Department = "Finance",
                    AccessLevel = "AllEmployees",
                    ChunksCount = 3,
                    UploadedById = admin.Id,
                    UploadedByName = admin.FullName
                },
                new KnowledgeDocument
                {
                    DocumentKey = "doc-sec-ops",
                    FileName = "Security_Incident_and_Escalation_Matrix.txt",
                    Department = "Security",
                    AccessLevel = "AdminOnly",
                    ChunksCount = 3,
                    UploadedById = admin.Id,
                    UploadedByName = admin.FullName
                }
            );

            db.AuditLogs.Add(new AuditLog
            {
                UserId = admin.Id,
                UserEmail = admin.Email,
                UserRole = admin.Role,
                Action = "SYSTEM_INITIALIZED",
                EntityType = "System",
                EntityId = "bootstrap",
                Details = "Seeded initial enterprise users, tickets, and 5 knowledge policy documents."
            });

            await db.SaveChangesAsync();
        }
    }
}
