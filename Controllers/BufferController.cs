using Ins4ImageStudio.Services;
using Microsoft.AspNetCore.Mvc;

namespace Ins4ImageStudio.Controllers;

[ApiController]
[Route("api/buffer")]
public sealed class BufferController(BufferPublishingService buffer, IUserSocialConnectionsService socialConnections) : ControllerBase
{
    [HttpGet("test")]
    public async Task<IActionResult> Test(CancellationToken ct)
    {
        try
        {
            var organizations = await buffer.GetOrganizationsAsync(ct);
            return Ok(new { success = true, message = "اتصال Buffer برقرار است.", organizations });
        }
        catch (BufferPublishingException ex) { return StatusCode(ex.StatusCode, new { success = false, error = ex.Message }); }
    }

    [HttpGet("channels")]
    public async Task<IActionResult> Channels([FromQuery] string organizationId, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(organizationId)) return BadRequest(new { success = false, error = "شناسه سازمان Buffer لازم است." });
        try
        {
            var channels = await buffer.GetInstagramChannelsAsync(organizationId, ct);
            return Ok(new { success = true, channels });
        }
        catch (BufferPublishingException ex) { return StatusCode(ex.StatusCode, new { success = false, error = ex.Message }); }
    }

    [HttpPost("selection")]
    public async Task<IActionResult> SaveSelection([FromBody] BufferSelectionRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.OrganizationId) || string.IsNullOrWhiteSpace(request.ChannelId))
            return BadRequest(new { success = false, error = "یک سازمان و کانال انتخاب کنید." });
        try
        {
            var channels = await buffer.GetInstagramChannelsAsync(request.OrganizationId, ct);
            var selected = channels.SingleOrDefault(x => x.Id == request.ChannelId && !x.Disconnected && !x.Locked);
            if (selected is null) return BadRequest(new { success = false, error = "کانال انتخابی در سازمان شما معتبر یا فعال نیست." });
            await socialConnections.SaveBufferSelectionAsync(request.OrganizationId, selected.Id, selected.Name, ct);
            return Ok(new { success = true });
        }
        catch (BufferPublishingException ex) { return StatusCode(ex.StatusCode, new { success = false, error = ex.Message }); }
    }

    public sealed class BufferSelectionRequest
    {
        public string? OrganizationId { get; init; }
        public string? ChannelId { get; init; }
    }
}
