using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Alora.Data;
using Alora.Models;

namespace Alora.Controllers;

// Every agent screen inherits from this, so [Authorize(Roles = "Agent")] is applied once, in one place.
// AgentId is who is logged in. Every query in a subclass must filter on it (the ownership check).
[Authorize(Roles = Roles.Agent)]
public abstract class AgentController : Controller
{
    protected readonly ApplicationDbContext Db;
    protected AgentController(ApplicationDbContext db) => Db = db;

    protected string AgentId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;
}
