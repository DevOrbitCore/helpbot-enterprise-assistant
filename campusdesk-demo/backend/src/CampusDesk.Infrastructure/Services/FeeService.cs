using System.Security.Cryptography;
using CampusDesk.Infrastructure.Data;
using CampusDesk.Models.Dtos;
using CampusDesk.Models.Entities;
using CampusDesk.Models.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace CampusDesk.Infrastructure.Services;

public interface IFeeService
{
    Task<Dictionary<string, object?>> ListFeesAsync(AuthenticatedUserDto currentUser, CancellationToken ct = default);
    Task<Dictionary<string, object?>> CreateFeeAsync(FeeCreateRequest request, AuthenticatedUserDto currentUser, CancellationToken ct = default);
    Task<Dictionary<string, object?>> UpdateFeeAsync(int feeId, FeeUpdateRequest request, AuthenticatedUserDto currentUser, CancellationToken ct = default);
    Task<Dictionary<string, object?>> ProcessDemoPaymentAsync(int feeId, SimulatedPaymentRequest request, AuthenticatedUserDto currentUser, CancellationToken ct = default);
}

public sealed class FeeService : IFeeService
{
    private readonly CampusDeskDbContext _db;

    public FeeService(CampusDeskDbContext db) => _db = db;

    public async Task<Dictionary<string, object?>> ListFeesAsync(AuthenticatedUserDto currentUser, CancellationToken ct = default)
    {
        var role = currentUser.Role;
        var uid = currentUser.Id;

        var feeQuery = _db.FeeAssignments
            .AsNoTracking()
            .Include(f => f.Student).ThenInclude(s => s.StudentProfile)
            .Include(f => f.Assigner)
            .AsQueryable();

        var txnQuery = _db.PaymentTransactions
            .AsNoTracking()
            .Include(t => t.FeeAssignment)
            .Include(t => t.Student)
            .AsQueryable();

        if (role == "student")
        {
            feeQuery = feeQuery.Where(f => f.StudentId == uid);
            txnQuery = txnQuery.Where(t => t.StudentId == uid);
        }
        else if (role == "professor")
        {
            feeQuery = feeQuery.Where(f => f.AssignedBy == uid);
            txnQuery = txnQuery.Where(t => t.FeeAssignment.AssignedBy == uid);
        }

        var feeEntities = await feeQuery.ToListAsync(ct);
        var orderedFees = role == "student"
            ? feeEntities.OrderBy(f => f.Status == "Pending" ? 0 : f.Status == "Partial" ? 1 : 2).ThenBy(f => f.DueDate).ToList()
            : feeEntities.OrderByDescending(f => f.CreatedAt).ToList();

        var txnEntities = await txnQuery.OrderByDescending(t => t.CreatedAt).ToListAsync(ct);

        var totalAssigned = Math.Round(orderedFees.Sum(f => f.Amount), 2);
        var totalPaid = Math.Round(orderedFees.Sum(f => f.PaidAmount), 2);
        var outstanding = Math.Round(Math.Max(0m, totalAssigned - totalPaid), 2);

        return new Dictionary<string, object?>
        {
            ["summary"] = new Dictionary<string, object?>
            {
                ["total_assigned"] = totalAssigned,
                ["total_paid"] = totalPaid,
                ["pending_count"] = orderedFees.Count(f => f.Status != "Paid"),
                ["outstanding_balance"] = outstanding
            },
            ["fees"] = orderedFees.Select(f => MapFee(f, role != "student")).ToList(),
            ["transactions"] = txnEntities.Select(t => MapTransaction(t, role != "student")).ToList()
        };
    }

    public async Task<Dictionary<string, object?>> CreateFeeAsync(FeeCreateRequest request, AuthenticatedUserDto currentUser, CancellationToken ct = default)
    {
        var student = await _db.Users.FirstOrDefaultAsync(u => u.Id == request.StudentId && u.Role == "student", ct)
            ?? throw new NotFoundException("Target student account not found.");

        var now = DateTimeOffset.UtcNow;
        var fee = new FeeAssignment
        {
            StudentId = student.Id,
            AssignedBy = currentUser.Id,
            Title = request.Title.Trim(),
            Description = request.Description.Trim(),
            Amount = Math.Round(request.Amount, 2),
            PaidAmount = 0m,
            DueDate = request.DueDate.Trim(),
            Status = "Pending",
            CreatedAt = now,
            UpdatedAt = now
        };

        _db.FeeAssignments.Add(fee);
        await _db.SaveChangesAsync(ct);
        return MapFee(fee, false);
    }

    public async Task<Dictionary<string, object?>> UpdateFeeAsync(int feeId, FeeUpdateRequest request, AuthenticatedUserDto currentUser, CancellationToken ct = default)
    {
        var fee = await _db.FeeAssignments.FirstOrDefaultAsync(f => f.Id == feeId, ct)
            ?? throw new NotFoundException("Fee assignment not found.");

        if (currentUser.Role == "professor" && fee.AssignedBy != currentUser.Id)
            throw new ForbiddenException("You can only update fee assignments you created.");

        if (request.Amount.HasValue && request.Amount.Value < fee.PaidAmount)
            throw new BadRequestException("New amount cannot be less than the amount already paid.");

        if (request.Title is not null) fee.Title = request.Title.Trim();
        if (request.Description is not null) fee.Description = request.Description.Trim();
        if (request.Amount.HasValue) fee.Amount = Math.Round(request.Amount.Value, 2);
        if (request.DueDate is not null) fee.DueDate = request.DueDate.Trim();

        fee.Status = fee.PaidAmount >= fee.Amount ? "Paid" : (fee.PaidAmount > 0 ? "Partial" : "Pending");
        fee.UpdatedAt = DateTimeOffset.UtcNow;

        await _db.SaveChangesAsync(ct);
        return MapFee(fee, false);
    }

    public async Task<Dictionary<string, object?>> ProcessDemoPaymentAsync(int feeId, SimulatedPaymentRequest request, AuthenticatedUserDto currentUser, CancellationToken ct = default)
    {
        var fee = await _db.FeeAssignments.FirstOrDefaultAsync(f => f.Id == feeId, ct)
            ?? throw new NotFoundException("Fee assignment not found.");

        if (fee.StudentId != currentUser.Id)
            throw new ForbiddenException("You can only pay your own assigned fees.");

        if (fee.Status == "Paid")
            throw new ConflictException("This fee is already fully paid.");

        var balance = Math.Round(fee.Amount - fee.PaidAmount, 2);
        var payAmount = Math.Round(request.Amount, 2);
        if (payAmount > balance + 0.001m)
            throw new BadRequestException($"Payment amount (${payAmount:F2}) exceeds remaining balance (${balance:F2}).");

        var now = DateTimeOffset.UtcNow;
        var suffix = Convert.ToHexString(RandomNumberGenerator.GetBytes(3));
        var receiptNo = $"DEMO-RCPT-{now:yyyyMMddHHmmss}-{suffix}";

        if (request.Outcome == "failure")
        {
            var failedTxn = new PaymentTransaction
            {
                ReceiptNumber = receiptNo,
                FeeAssignmentId = fee.Id,
                StudentId = currentUser.Id,
                Amount = payAmount,
                Status = "Failed",
                PaymentMethodLabel = "Simulated Demo Gateway",
                IsSimulated = true,
                FailureReason = "Simulated payment failure scenario triggered by user",
                CreatedAt = now
            };
            _db.PaymentTransactions.Add(failedTxn);
            await _db.SaveChangesAsync(ct);

            return new Dictionary<string, object?>
            {
                ["payment_status"] = "Failed",
                ["message"] = "Simulated payment failed. No balance was deducted.",
                ["transaction"] = MapTransaction(failedTxn, false),
                ["fee"] = MapFee(fee, false)
            };
        }

        fee.PaidAmount = Math.Round(fee.PaidAmount + payAmount, 2);
        fee.Status = fee.PaidAmount >= fee.Amount - 0.001m ? "Paid" : "Partial";
        fee.UpdatedAt = now;

        var successTxn = new PaymentTransaction
        {
            ReceiptNumber = receiptNo,
            FeeAssignmentId = fee.Id,
            StudentId = currentUser.Id,
            Amount = payAmount,
            Status = "Success",
            PaymentMethodLabel = "Simulated Demo Gateway",
            IsSimulated = true,
            FailureReason = "",
            CreatedAt = now
        };
        _db.PaymentTransactions.Add(successTxn);
        await _db.SaveChangesAsync(ct);

        return new Dictionary<string, object?>
        {
            ["payment_status"] = "Success",
            ["message"] = $"Simulated demo payment of ${payAmount:F2} completed. Receipt {receiptNo} generated.",
            ["transaction"] = MapTransaction(successTxn, false),
            ["fee"] = MapFee(fee, false)
        };
    }

    private static Dictionary<string, object?> MapFee(FeeAssignment f, bool includeStudent)
    {
        var d = new Dictionary<string, object?>
        {
            ["id"] = f.Id,
            ["student_id"] = f.StudentId,
            ["assigned_by"] = f.AssignedBy,
            ["assigned_by_name"] = f.Assigner?.FullName,
            ["title"] = f.Title,
            ["description"] = f.Description,
            ["amount"] = f.Amount,
            ["paid_amount"] = f.PaidAmount,
            ["balance_due"] = Math.Round(f.Amount - f.PaidAmount, 2),
            ["due_date"] = f.DueDate,
            ["status"] = f.Status,
            ["created_at"] = f.CreatedAt.ToString("O"),
            ["updated_at"] = f.UpdatedAt.ToString("O")
        };
        if (includeStudent)
        {
            d["student_name"] = f.Student?.FullName;
            d["student_code"] = f.Student?.StudentProfile?.StudentCode;
        }
        return d;
    }

    private static Dictionary<string, object?> MapTransaction(PaymentTransaction t, bool includeStudent)
    {
        var d = new Dictionary<string, object?>
        {
            ["id"] = t.Id,
            ["receipt_number"] = t.ReceiptNumber,
            ["fee_assignment_id"] = t.FeeAssignmentId,
            ["fee_title"] = t.FeeAssignment?.Title,
            ["student_id"] = t.StudentId,
            ["amount"] = t.Amount,
            ["status"] = t.Status,
            ["payment_method_label"] = t.PaymentMethodLabel,
            ["is_simulated"] = t.IsSimulated,
            ["failure_reason"] = t.FailureReason,
            ["created_at"] = t.CreatedAt.ToString("O")
        };
        if (includeStudent)
            d["student_name"] = t.Student?.FullName;
        return d;
    }
}
