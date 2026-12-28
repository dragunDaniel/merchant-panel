using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace MerchantPanel.Accounts;

/// <summary>The panel's own database: users and roles. Payments stay in payment-orchestrator.</summary>
public class PanelDbContext(DbContextOptions<PanelDbContext> options)
    : IdentityDbContext<IdentityUser, IdentityRole, string>(options);
