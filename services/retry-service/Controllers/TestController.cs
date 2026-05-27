using Microsoft.AspNetCore.Mvc;

namespace core_service.Controllers;

[ApiController]
[Route("api/test")]
public class TestController : ControllerBase
{
    [HttpGet]
    public IActionResult Get()
    {
        return Ok(new
        {
            service = "retry-service",
            status = "running"
        });
    }
}
