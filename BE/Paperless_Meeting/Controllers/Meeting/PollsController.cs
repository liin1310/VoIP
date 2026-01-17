using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Paperless_Meeting.DTOs.Poll;
using Paperless_Meeting.Models;
using Paperless_Meeting.Repositories.Meeting;
using Paperless_Meeting.Repositories.Participant;
using Paperless_Meeting.Services.Poll; 
using System.Security.Claims;

namespace Paperless_Meeting.Controllers.Poll
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize]
    public class PollsController : ControllerBase
    {
        private readonly IPollService _pollService;
        private readonly IMeetingService _meetingService;
        private readonly IParticipantService _participantService;

        public PollsController(
            IPollService pollService, 
            IMeetingService meetingService, 
            IParticipantService participantService)
        {
            _pollService = pollService;
            _meetingService = meetingService;
            _participantService = participantService;
        }

        // 1. TẠO CUỘC BÌNH CHỌN (POLL)
        [HttpPost]
        [Authorize(Roles = "Admin,SuperAdmin")]
        public async Task<IActionResult> CreatePoll([FromBody] PollCreateRequestDto requestDto)
        {
            if (!ModelState.IsValid) return BadRequest(ModelState);

            // 1. Kiểm tra Meeting có tồn tại không
            var meeting = await _meetingService.GetMeetingByIdAsync(requestDto.MeetingId);
            if (meeting == null)
                return NotFound("Không tìm thấy cuộc họp.");

            // 2. Kiểm tra thời gian cuộc họp 
            if (DateTime.UtcNow > meeting.EndTime)
                return BadRequest("Cuộc họp đã kết thúc, không thể tạo bình chọn.");

            // 3. Lấy ID người tạo
            var creatorId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier));

            // 4. Gọi Service tạo Poll
            var createdPoll = await _pollService.CreatePollAsync(requestDto, creatorId);

            // Trả về kết quả
            return CreatedAtAction(nameof(GetPollById), new { id = createdPoll.PollId }, createdPoll);
        }

        // 2. THỰC HIỆN BỎ PHIẾU (VOTE)
        [HttpPost("{pollId}/vote")]
        public async Task<IActionResult> SubmitVote(int pollId, [FromBody] PollVoteRequestDto requestDto)
        {
            // 1. Lấy thông tin Poll
            var poll = await _pollService.GetPollByIdAsync(pollId);
            if (poll == null) return NotFound("Không tìm thấy cuộc bình chọn.");

            // 2. Kiểm tra trạng thái Poll
            if (poll.Status == Models.Poll.PollStatus.Closed.ToString())
                return BadRequest("Cuộc bình chọn đã đóng.");

            // 3. Lấy UserId hiện tại
            var userId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier));

            // 4. KIỂM TRA QUYỀN
            var participants = await _participantService.GetMeetingParticipantsAsync(poll.MeetingId);
            var isParticipant = participants.Any(p => p.UserId == userId);
            
            if (!isParticipant) 
            {
                return BadRequest("Bạn không phải là thành viên của cuộc họp này.");
            }

            // 5. Kiểm tra xem User đã vote chưa
            var hasVoted = await _pollService.HasUserVotedAsync(pollId, userId);
            if (hasVoted)
                return BadRequest("Bạn đã thực hiện bình chọn cho câu hỏi này rồi.");

            // 6. Thực hiện lưu Vote
            var success = await _pollService.SubmitVoteAsync(pollId, userId, requestDto.Choice);
            
            if (!success) return StatusCode(500, "Có lỗi xảy ra khi lưu phiếu bầu.");

            return Ok(new { message = "Bình chọn thành công.", choice = requestDto.Choice });
        }

        //lấy chi tiết Poll 
        [HttpGet("{id}")]
        public async Task<IActionResult> GetPollById(int id)
        {
            var poll = await _pollService.GetPollByIdAsync(id);
            if (poll == null) return NotFound();
            return Ok(poll);
        }
        
        // Kết thúc bình chọn
        [HttpPut("{id}/close")]
        [Authorize(Roles = "Admin,SuperAdmin")]
        public async Task<IActionResult> ClosePoll(int id)
        {
             var success = await _pollService.ClosePollAsync(id);
            if (!success) return BadRequest("Không thể đóng cuộc bình chọn (hoặc không tìm thấy).");
            return Ok("Đã đóng bình chọn.");
        }
    }
}