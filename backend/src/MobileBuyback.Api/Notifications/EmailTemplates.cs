using System.Globalization;
using System.Net;

namespace MobileBuyback.Api.Notifications;

public record EmailMessage(string To, string Subject, string Html, string Text);

/// <summary>The few emails the system sends. Everything inserted is HTML-encoded.</summary>
public static class EmailTemplates
{
    private static string E(string s) => WebUtility.HtmlEncode(s);
    private static string Wrap(string shop, string body) =>
        $"<div style=\"font-family:Arial,Helvetica,sans-serif;max-width:520px;margin:auto;padding:16px;color:#111\"><h2 style=\"margin:0 0 12px\">{E(shop)}</h2>{body}" +
        "<p style=\"color:#666;font-size:12px;margin-top:24px\">This is an automatic message. Please do not share it with anyone.</p></div>";

    public static EmailMessage Test(string to, string shop) => new(to, $"Test email from {shop}",
        Wrap(shop, "<p>This is a test email. If you can read it, sending works.</p>"), $"This is a test email from {shop}. If you can read it, sending works.");

    public static EmailMessage Otp(string to, string shop, string code, int minutes) => new(to, $"{code} is your {shop} code",
        Wrap(shop, $"<p>Your code to find your buyback request is:</p><p style=\"font-size:32px;letter-spacing:6px;font-weight:bold\">{E(code)}</p><p>It works for {minutes} minutes. If you did not ask for it, ignore this email.</p>"),
        $"Your {shop} code is {code}. It works for {minutes} minutes. If you did not ask for it, ignore this email.");

    public static EmailMessage ActionCode(string to, string shop, string code, string what) => new(to, $"{code} is your {shop} code",
        Wrap(shop, $"<p>Give this code to our staff only to {E(what)}:</p><p style=\"font-size:32px;letter-spacing:6px;font-weight:bold\">{E(code)}</p><p>It works for 10 minutes. If you did not expect it, do not share it.</p>"),
        $"Your {shop} code is {code}. Give it to our staff only to {what}. It works for 10 minutes.");

    public static EmailMessage RequestReceived(string to, string shop, string reference, string device, string? trackUrl) => new(to, $"Your request {reference} was received",
        Wrap(shop, $"<p>Thank you. We received your request to sell your <strong>{E(device)}</strong>.</p><p>Your reference number: <strong style=\"font-size:20px\">{E(reference)}</strong></p>" +
            "<p>Keep this email. You need the reference number and your mobile number to track your request.</p>" +
            (trackUrl is null ? "" : $"<p><a href=\"{E(trackUrl)}\" style=\"background:#0b5fff;color:#fff;padding:10px 16px;border-radius:6px;text-decoration:none;display:inline-block\">Track my request</a></p>")),
        $"Thank you. We received your request to sell your {device}. Your reference number: {reference}. Keep it with your mobile number to track your request." + (trackUrl is null ? "" : $" {trackUrl}"));

    public static EmailMessage Bill(string to, string shop, string number, decimal amount, string device, string billUrl) => new(to, $"Your purchase bill {number}",
        Wrap(shop, $"<p>Thank you for selling your <strong>{E(device)}</strong> to us.</p><p>Bill number <strong>{E(number)}</strong><br />Amount paid: <strong>₹{amount.ToString("N2", CultureInfo.GetCultureInfo("en-IN"))}</strong></p>" +
            $"<p><a href=\"{E(billUrl)}\" style=\"background:#0b5fff;color:#fff;padding:10px 16px;border-radius:6px;text-decoration:none;display:inline-block\">View or save your bill</a></p><p>On the bill page use Print → Save as PDF.</p>"),
        $"Thank you for selling your {device}. Bill {number}, amount paid ₹{amount.ToString("0.00", CultureInfo.InvariantCulture)}. View or save it: {billUrl}");
}
