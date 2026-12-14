using CivicAssist.Api.Domain;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace CivicAssist.Api.Data;

/// <summary>Development-only seed data. Runs once on an empty database.</summary>
public static class DbSeeder
{
    public const string DevPassword = "Passw0rd!";

    public static async Task SeedAsync(CivicDbContext db, IPasswordHasher<User> hasher, CancellationToken ct = default)
    {
        if (await db.Departments.AnyAsync(ct))
            return;

        var publicWorks = new Department { Name = "Public Works" };
        var transport = new Department { Name = "Transportation" };
        var utilities = new Department { Name = "Water & Utilities" };
        var sanitation = new Department { Name = "Sanitation" };
        var parks = new Department { Name = "Parks & Recreation" };
        var permits = new Department { Name = "Licensing & Permits" };
        db.Departments.AddRange(publicWorks, transport, utilities, sanitation, parks, permits);

        var pothole = new Category { Name = "Pothole / Road Damage", DefaultDepartment = transport };
        var streetlight = new Category { Name = "Streetlight Outage", DefaultDepartment = publicWorks };
        var water = new Category { Name = "Water / Sewer Issue", DefaultDepartment = utilities };
        var garbage = new Category { Name = "Missed Garbage Collection", DefaultDepartment = sanitation };
        var park = new Category { Name = "Park Maintenance", DefaultDepartment = parks };
        var permit = new Category { Name = "Permit / License Query", DefaultDepartment = permits };
        var other = new Category { Name = "Other", DefaultDepartment = publicWorks };
        db.Categories.AddRange(pothole, streetlight, water, garbage, park, permit, other);

        User NewUser(string email, string name, UserRole role, Department? dept = null)
        {
            var u = new User { Email = email, FullName = name, Role = role, Department = dept };
            u.PasswordHash = hasher.HashPassword(u, DevPassword);
            return u;
        }

        var asha = NewUser("asha@citizen.local", "Asha Patil", UserRole.Citizen);
        var rahul = NewUser("rahul@citizen.local", "Rahul Mehta", UserRole.Citizen);
        var admin = NewUser("admin@city.local", "Priya Admin", UserRole.Staff);
        var works = NewUser("works@city.local", "Vikram Works", UserRole.Staff, publicWorks);
        var roads = NewUser("roads@city.local", "Neha Roads", UserRole.Staff, transport);
        var water1 = NewUser("water@city.local", "Arjun Water", UserRole.Staff, utilities);
        db.Users.AddRange(asha, rahul, admin, works, roads, water1);

        var now = DateTime.UtcNow;
        ServiceRequest Req(User citizen, string title, string desc, string loc, int daysAgo,
            RequestStatus status = RequestStatus.Open, Category? cat = null, Priority? pr = null,
            User? assignee = null, double? resolvedAfterHours = null)
        {
            var created = now.AddDays(-daysAgo);
            var r = new ServiceRequest
            {
                Title = title, Description = desc, Location = loc, Citizen = citizen,
                Status = status, Category = cat, Department = cat?.DefaultDepartment, Priority = pr,
                AssignedTo = assignee,
                TriageStatus = cat is null ? TriageStatus.Pending : TriageStatus.Manual,
                CreatedAt = created,
                UpdatedAt = created,
                ResolvedAt = resolvedAfterHours is { } h ? created.AddHours(h) : null
            };
            r.History.Add(new RequestHistory
            {
                Action = "Created", NewValue = nameof(RequestStatus.Open), ChangedBy = citizen, CreatedAt = created
            });
            return r;
        }

        await db.SaveChangesAsync(ct);

        ServiceRequest[] requests =
        [
            Req(asha, "Streetlight not working near bus stop", "The streetlight next to the MG Road bus stop has been off for 4 nights. The area is very dark.", "MG Road bus stop, Ward 12", 13,
                RequestStatus.Resolved, streetlight, Priority.Medium, works, 30),
            Req(asha, "Large pothole on FC Road", "Deep pothole in the left lane, two-wheelers are swerving to avoid it.", "FC Road near Deccan corner", 10,
                RequestStatus.InProgress, pothole, Priority.High, roads),
            Req(rahul, "Water leaking from main pipe", "Clean water has been gushing from a broken pipe on the footpath since morning.", "Lane 5, Koregaon Park", 7,
                RequestStatus.Assigned, water, Priority.High, water1),
            Req(rahul, "Garbage not collected for a week", "Our society's garbage has not been picked up since last Monday.", "Sunshine Society, Baner", 5,
                RequestStatus.Open, garbage, Priority.Medium),
            Req(asha, "Broken swing in children's park", "One of the swings has a broken chain and is dangerous for kids.", "Shivaji Park, Kothrud", 4,
                RequestStatus.Closed, park, Priority.Low, works, 72),
            Req(rahul, "How do I renew my shop license?", "My shop license expires next month. What documents are needed for renewal?", "Online", 2),
            Req(asha, "Sparking wire hanging from pole", "A live wire is hanging low from the electric pole and sparking in the rain.", "Paud Road, opposite petrol pump", 1),
            Req(rahul, "Road cave-in after rain", "Part of the road has caved in after last night's rain, near the school gate.", "Aundh, near Model School", 0)
        ];

        // Save one at a time so identity ids follow creation order (oldest = lowest id).
        foreach (var request in requests)
        {
            db.ServiceRequests.Add(request);
            await db.SaveChangesAsync(ct);
        }
    }
}
