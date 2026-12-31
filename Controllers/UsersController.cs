using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Mvc;
using UserListApp.Models;
using UserListApp.Services;

namespace UserListApp.Controllers;

public class UsersController(Users users, ConfirmationMail mail) : Controller
{
    private long CurrentId => long.Parse(User.Identity!.Name!);

    [HttpGet("/")]
    public async Task<IActionResult> Index()
    {
        var members = await users.List();
        var current = members.Find(member => member.Id == CurrentId);

        if (current is null || current.Blocked)
            return await SignOutUser("/login?status=revoked");

        return View(new DirectoryViewModel(current, members));
    }

    [HttpPost("/logout")]
    public Task<IActionResult> Logout() => SignOutUser("/login");

    [HttpPost("/resend")]
    public async Task<IActionResult> Resend()
    {
        var current = await users.ConfirmationRecipient(CurrentId);

        if (current is null)
            return await SignOutUser("/login?status=revoked");

        var (email, verified) = current.Value;
        var sent = verified || await mail.Send(CurrentId, email);
        var message = verified ? "Your email is already verified."
            : sent ? "Confirmation email sent. Check your inbox."
            : "We couldn’t send the confirmation email. Please try again later.";

        if (Request.Headers.Accept == "application/json")
            return Json(new { success = sent, message });

        TempData[sent ? "Success" : "Error"] = message;

        return RedirectToAction(nameof(Index));
    }

    [HttpPost("/")]
    public async Task<IActionResult> Apply(string operation, long[] ids)
    {
        if (operation == "delete-unverified")
        {
            var (removed, deletedCurrent) = await users.DeleteUnverified(CurrentId);

            if (deletedCurrent)
                return await SignOutUser("/login?status=revoked");

            TempData["Success"] = removed == 0
                ? "No unverified accounts to delete."
                : $"{removed} unverified {(removed == 1 ? "account" : "accounts")} deleted.";

            return RedirectToAction(nameof(Index));
        }

        if (!ModelState.IsValid || ids.Length == 0 || operation is not ("block" or "unblock" or "delete"))
        {
            TempData["Error"] = "Choose an action and select at least one user.";

            return RedirectToAction(nameof(Index));
        }

        var count = await users.Apply(operation, ids);

        if (ids.Contains(CurrentId) && operation != "unblock")
            return await SignOutUser("/login?status=revoked");

        var verb = operation switch { "block" => "blocked", "unblock" => "unblocked", _ => "deleted" };
        TempData["Success"] = count == 0 ? "No accounts needed updating." : $"{count} {(count == 1 ? "user" : "users")} {verb}.";

        return RedirectToAction(nameof(Index));
    }

    private async Task<IActionResult> SignOutUser(string path)
    {
        await HttpContext.SignOutAsync();

        return Redirect(path);
    }
}
