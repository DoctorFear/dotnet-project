using AncientBook.Application.Common;
using AncientBook.Application.Common.Interfaces;
using AncientBook.Application.DTOs.Auth;
using AncientBook.Application.Interfaces;
using AncientBook.Domain.Entities;
using AncientBook.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using System;
using System.Threading.Tasks;

namespace AncientBook.Application.Services
{
    public class AuthService : IAuthService
    {
        private readonly IUserRepository _userRepository;
        private readonly IPasswordHasher _passwordHasher;
        private readonly IEmailService _emailService;
        private readonly ITokenService _tokenService;
        private readonly IAuditLogService _auditLogService;
        private readonly IWorkflowDbContext _workflow;

        private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, List<DateTime>> _forgotPasswordRateLimitMap = new();

        public AuthService(
            IUserRepository userRepository,
            IPasswordHasher passwordHasher,
            IEmailService emailService,
            ITokenService tokenService,
            IAuditLogService auditLogService,
            IWorkflowDbContext workflow)
        {
            _userRepository = userRepository;
            _passwordHasher = passwordHasher;
            _emailService = emailService;
            _tokenService = tokenService;
            _auditLogService = auditLogService;
            _workflow = workflow;
        }

        public async Task<ApiResponse<RegisterResponseDto>> RegisterAsync(RegisterRequestDto request)
        {
            // 1. Kiểm tra Username (bắt buộc duy nhất theo BR01 & E2)
            if (await _userRepository.ExistsByUsernameAsync(request.Username.Trim()))
            {
                return ApiResponse<RegisterResponseDto>.Fail("Tên đăng nhập đã tồn tại trong hệ thống.");
            }

            // 2. Kiểm tra Email (bắt buộc duy nhất theo BR01 & E2)
            if (await _userRepository.ExistsByEmailAsync(request.Email.Trim().ToLower()))
            {
                return ApiResponse<RegisterResponseDto>.Fail("Địa chỉ email này đã được sử dụng.");
            }

            var defaultTierId = await _workflow.Set<MembershipTier>().AsNoTracking()
                .OrderBy(t => t.DisplayOrder).ThenBy(t => t.MinSpending)
                .Where(t => t.IsActive)
                .Select(t => (int?)t.Id).FirstOrDefaultAsync();
            if (!defaultTierId.HasValue)
                return ApiResponse<RegisterResponseDto>.Fail("Hệ thống chưa cấu hình hạng thành viên mặc định.");

            var passwordHash = _passwordHasher.HashPassword(request.Password);

            var user = new User
            {
                Username = request.Username.Trim(),
                Email = request.Email.Trim().ToLower(),
                FullName = request.FullName.Trim(),
                PhoneNumber = request.PhoneNumber?.Trim(),
                PasswordHash = passwordHash,
                Role = UserRole.Member,
                MembershipTierId = defaultTierId.Value,
                FPoints = 0,
                IsActive = true
            };

            await _userRepository.AddAsync(user);
            await _userRepository.SaveChangesAsync();

            var responseData = new RegisterResponseDto
            {
                UserId = user.Id,
                Username = user.Username,
                Email = user.Email,
                FullName = user.FullName,
                Role = user.Role.ToString(),
                FPoints = user.FPoints,
                CreatedAt = user.CreatedAt
            };

            return ApiResponse<RegisterResponseDto>.Ok(responseData, "Đăng ký tài khoản thành công!");
        }

        public async Task<ApiResponse<LoginResponseDto>> LoginAsync(LoginRequestDto request, string? ipAddress = null)
        {
            var identifier = request.Username?.Trim() ?? string.Empty;
            var user = await _userRepository.GetByUsernameAsync(identifier)
                       ?? await _userRepository.GetByEmailAsync(identifier);

            if (user == null || string.IsNullOrEmpty(user.PasswordHash) || !_passwordHasher.VerifyPassword(request.Password, user.PasswordHash))
            {
                return ApiResponse<LoginResponseDto>.Fail("Tên đăng nhập hoặc mật khẩu không chính xác");
            }

            if (!user.IsActive)
            {
                return ApiResponse<LoginResponseDto>.Fail("Tài khoản của bạn hiện đang bị khóa. Vui lòng liên hệ quản trị viên để được hỗ trợ");
            }

            var refreshToken = Guid.NewGuid().ToString("N") + Guid.NewGuid().ToString("N");
            user.RefreshToken = refreshToken;
            user.RefreshTokenExpiryTime = DateTime.UtcNow.AddDays(3);
            await _userRepository.SaveChangesAsync();

            var accessToken = _tokenService.GenerateAccessToken(user);

            // =========================================================================
            // ĐIỀU KIỆN AUDIT LOG:
            // Chỉ ghi nhận khi Admin / Staff / Shipper đăng nhập thành công.
            // Khách hàng (Member) đăng nhập: BỎ QUA HOÀN TOÀN
            // =========================================================================
            if (user.Role != UserRole.Member)
            {
                await _auditLogService.LogAsync(
                    action: "LOGIN",
                    module: "AUTH",
                    entityName: "Users",
                    recordId: user.Id.ToString(),
                    oldValues: null,
                    newValues: null,
                    details: $"Tài khoản nội bộ @{user.Username} ({user.Role}) đăng nhập thành công vào hệ thống",
                    userId: user.Id,
                    ipAddress: ipAddress
                );
            }

            var membershipTierName = user.MembershipTierId.HasValue
                ? await _workflow.Set<MembershipTier>().AsNoTracking()
                    .Where(t => t.Id == user.MembershipTierId.Value)
                    .Select(t => t.TierName).FirstOrDefaultAsync()
                : null;
            var responseData = new LoginResponseDto
            {
                UserId = user.Id,
                Username = user.Username,
                Email = user.Email,
                FullName = user.FullName,
                Role = user.Role.ToString(),
                FPoints = user.FPoints,
                MembershipTierName = membershipTierName,
                AccessToken = accessToken,
                RefreshToken = refreshToken
            };

            return ApiResponse<LoginResponseDto>.Ok(responseData, "Đăng nhập thành công!");
        }

        public async Task<ApiResponse<LoginResponseDto>> RefreshTokenAsync(string incomingRefreshToken)
        {
            var user = await _userRepository.GetByRefreshTokenAsync(incomingRefreshToken);

            if (user == null || user.RefreshTokenExpiryTime <= DateTime.UtcNow)
            {
                return ApiResponse<LoginResponseDto>.Fail("Phiên đăng nhập đã hết hạn (quá 3 ngày không hoạt động). Vui lòng đăng nhập lại.");
            }

            var newRefreshToken = Guid.NewGuid().ToString("N") + Guid.NewGuid().ToString("N");
            user.RefreshToken = newRefreshToken;
            user.RefreshTokenExpiryTime = DateTime.UtcNow.AddDays(3);
            await _userRepository.SaveChangesAsync();

            var newAccessToken = _tokenService.GenerateAccessToken(user);

            var membershipTierName = user.MembershipTierId.HasValue
                ? await _workflow.Set<MembershipTier>().AsNoTracking()
                    .Where(t => t.Id == user.MembershipTierId.Value)
                    .Select(t => t.TierName).FirstOrDefaultAsync()
                : null;
            var responseData = new LoginResponseDto
            {
                UserId = user.Id,
                Username = user.Username,
                Email = user.Email,
                FullName = user.FullName,
                Role = user.Role.ToString(),
                FPoints = user.FPoints,
                MembershipTierName = membershipTierName,
                AccessToken = newAccessToken,
                RefreshToken = newRefreshToken
            };

            return ApiResponse<LoginResponseDto>.Ok(responseData, "Làm mới phiên thành công!");
        }

        public async Task<ApiResponse<bool>> ForgotPasswordAsync(ForgotPasswordRequestDto request)
        {
            if (string.IsNullOrWhiteSpace(request.Username) || string.IsNullOrWhiteSpace(request.Email))
            {
                return ApiResponse<bool>.Fail("Tên đăng nhập và Email không được để trống.");
            }

            var cleanUsername = request.Username.Trim();
            var cleanEmail = request.Email.Trim().ToLower();

            // BR05: Giới hạn tối đa 03 yêu cầu khôi phục mật khẩu trong vòng 15 phút cho một cặp Tên đăng nhập/Email
            var rateKey = $"{cleanUsername.ToLower()}:{cleanEmail}";
            var now = DateTime.UtcNow;
            var attempts = _forgotPasswordRateLimitMap.GetOrAdd(rateKey, _ => new List<DateTime>());
            lock (attempts)
            {
                attempts.RemoveAll(t => t < now.AddMinutes(-15));
                if (attempts.Count >= 3)
                {
                    return ApiResponse<bool>.Fail("Bạn đã yêu cầu đặt lại mật khẩu quá số lần cho phép (tối đa 3 lần trong vòng 15 phút). Vui lòng thử lại sau ít phút!");
                }
                attempts.Add(now);
            }

            var user = await _userRepository.GetByUsernameAsync(cleanUsername);

            // A1: Nếu Tên đăng nhập hoặc Email không tồn tại hoặc không khớp trong CSDL -> Trả về thông báo thành công chung (BR06)
            if (user == null || !user.Email.Equals(cleanEmail, StringComparison.OrdinalIgnoreCase))
            {
                return ApiResponse<bool>.Ok(true, "Liên kết đặt lại mật khẩu đã được gửi về email của bạn. Vui lòng kiểm tra hộp thư!");
            }

            var resetToken = Guid.NewGuid().ToString("N");
            user.PasswordResetToken = resetToken;
            user.ResetTokenExpires = DateTime.UtcNow.AddMinutes(15);

            await _userRepository.SaveChangesAsync();

            try
            {
                string resetLink = $"http://localhost:5173/reset-password?token={resetToken}";
                string emailBody = $"Chào {user.FullName},<br><br>Hệ thống nhận được yêu cầu đặt lại mật khẩu cho tài khoản <b>{user.Username}</b>.<br>Vui lòng bấm vào liên kết sau để đặt lại mật khẩu mới (có hiệu lực trong 15 phút):<br><br><a href='{resetLink}' style='background-color:#0B409C;color:#ffffff;padding:10px 20px;text-decoration:none;border-radius:4px;display:inline-block;'>Đặt lại mật khẩu</a><br><br>Nếu bạn không thực hiện yêu cầu này, vui lòng bỏ qua thư này.";

                await _emailService.SendEmailAsync(user.Email, "Khôi phục mật khẩu hệ thống - AncientBook", emailBody);
            }
            catch (Exception)
            {
                return ApiResponse<bool>.Fail("Không thể gửi email xác thực lúc này. Vui lòng thử lại sau ít phút!");
            }

            return ApiResponse<bool>.Ok(true, "Liên kết đặt lại mật khẩu đã được gửi về email của bạn. Vui lòng kiểm tra hộp thư!");
        }

        public async Task<ApiResponse<bool>> VerifyResetTokenAsync(string token)
        {
            if (string.IsNullOrWhiteSpace(token))
            {
                return ApiResponse<bool>.Fail("Mã token không được để trống.");
            }

            var user = await _userRepository.GetByResetTokenAsync(token.Trim());
            if (user == null || user.ResetTokenExpires < DateTime.UtcNow)
            {
                return ApiResponse<bool>.Fail("Liên kết đã hết hạn hoặc không hợp lệ. Vui lòng gửi lại yêu cầu mới!");
            }

            return ApiResponse<bool>.Ok(true, "Token hợp lệ.");
        }

        public async Task<ApiResponse<bool>> ResetPasswordAsync(ResetPasswordRequestDto request, string? ipAddress = null)
        {
            var user = await _userRepository.GetByResetTokenAsync(request.Token.Trim());
            if (user == null || user.ResetTokenExpires < DateTime.UtcNow)
            {
                return ApiResponse<bool>.Fail("Liên kết đã hết hạn hoặc không hợp lệ. Vui lòng gửi lại yêu cầu mới!");
            }

            if (string.IsNullOrWhiteSpace(request.NewPassword) || request.NewPassword.Length < 6)
            {
                return ApiResponse<bool>.Fail("Mật khẩu mới phải có độ dài tối thiểu từ 6 ký tự trở lên.");
            }

            if (request.NewPassword != request.ConfirmPassword)
            {
                return ApiResponse<bool>.Fail("Mật khẩu xác nhận không trùng khớp.");
            }

            // BR01 & BR04: Mã hóa băm mật khẩu mới và cập nhật
            user.PasswordHash = _passwordHasher.HashPassword(request.NewPassword);

            // Hậu điều kiện 2 & BR02: Vô hiệu hóa liên kết xác thực vừa dùng (chỉ dùng 1 lần)
            user.PasswordResetToken = null;
            user.ResetTokenExpires = null;

            // Hậu điều kiện 3 & BR03: Thu hồi toàn bộ các phiên đăng nhập cũ trên các thiết bị khác
            user.RefreshToken = null;
            user.RefreshTokenExpiryTime = null;

            await _userRepository.SaveChangesAsync();

            // Hậu điều kiện 4 & BR06: Ghi Audit Log với giá trị mật khẩu che giấu dạng ***
            await _auditLogService.LogAsync(
                action: "RESET_PASSWORD",
                module: "AUTH",
                entityName: "Users",
                recordId: user.Id.ToString(),
                oldValues: "***",
                newValues: "***",
                details: $"Tài khoản @{user.Username} ({user.Role}) đã đặt lại mật khẩu thành công qua Quên mật khẩu",
                userId: user.Id,
                ipAddress: ipAddress
            );

            return ApiResponse<bool>.Ok(true, "Đổi mật khẩu thành công! Vui lòng đăng nhập lại.");
        }

        public async Task<ApiResponse<bool>> LogoutAsync(int userId, string? ipAddress = null)
        {
            var user = await _userRepository.GetByIdAsync(userId);
            if (user == null)
            {
                return ApiResponse<bool>.Fail("Không tìm thấy người dùng.");
            }

            user.RefreshToken = null;
            user.RefreshTokenExpiryTime = null;
            await _userRepository.SaveChangesAsync();   
            return ApiResponse<bool>.Ok(true, "Đăng xuất thành công!");
        }
    }
}