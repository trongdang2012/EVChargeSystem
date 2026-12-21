using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using System.Text;

namespace EVCharge.Payment.Services;

public class VnPayCallbackResult
{
    public bool IsValidSignature { get; set; }
    public bool IsSuccess { get; set; }
    public string TxnRef { get; set; } = string.Empty;
    public string? TransactionId { get; set; }
    public string? ResponseCode { get; set; }
    public string? BankCode { get; set; }
    public long? AmountVndTimes100 { get; set; }
    public string Message { get; set; } = string.Empty;
}

public interface IVnPayService
{
    string CreatePaymentUrl(string txnRef, string orderInfo, decimal amountVnd, HttpContext httpContext, string returnUrl);
    VnPayCallbackResult ProcessCallback(IQueryCollection query);
}

/// <summary>Tích hợp VNPay Sandbox chuẩn 2.1.0 (HMAC-SHA512) theo mô hình WebMVC.</summary>
public sealed class VnPayService(IConfiguration configuration) : IVnPayService
{
    public string CreatePaymentUrl(string txnRef, string orderInfo, decimal amountVnd, HttpContext httpContext, string returnUrl)
    {
        var tmnCode = configuration["VnPay:TmnCode"] ?? "";
        var hashSecret = configuration["VnPay:HashSecret"] ?? "";
        var baseUrl = configuration["VnPay:BaseUrl"] ?? "https://sandbox.vnpaytest.vn/paymentv2/vpcpay.html";
        var version = configuration["VnPay:Version"] ?? "2.1.0";
        var command = configuration["VnPay:Command"] ?? "pay";
        var currCode = configuration["VnPay:CurrCode"] ?? "VND";
        var locale = configuration["VnPay:Locale"] ?? "vn";

        var vnpParams = new SortedList<string, string>(new VnPayCompare());
        // Giờ Việt Nam (GMT+7) theo quy định VNPay
        var nowVn = DateTime.UtcNow.AddHours(7);
        var amount = ((long)decimal.Truncate(amountVnd * 100)).ToString(CultureInfo.InvariantCulture);

        vnpParams.Add("vnp_Version", version);
        vnpParams.Add("vnp_Command", command);
        vnpParams.Add("vnp_TmnCode", tmnCode);
        vnpParams.Add("vnp_Amount", amount);
        vnpParams.Add("vnp_CreateDate", nowVn.ToString("yyyyMMddHHmmss"));
        vnpParams.Add("vnp_CurrCode", currCode);
        vnpParams.Add("vnp_IpAddr", GetIpAddress(httpContext));
        vnpParams.Add("vnp_Locale", locale);
        vnpParams.Add("vnp_OrderInfo", orderInfo);
        vnpParams.Add("vnp_OrderType", "other");
        vnpParams.Add("vnp_ReturnUrl", returnUrl);
        vnpParams.Add("vnp_TxnRef", txnRef);

        var dataBuilder = new StringBuilder();
        foreach (var kv in vnpParams)
        {
            if (!string.IsNullOrEmpty(kv.Value))
            {
                dataBuilder.Append(WebUtility.UrlEncode(kv.Key) + "=" + WebUtility.UrlEncode(kv.Value) + "&");
            }
        }

        var queryString = dataBuilder.ToString();
        var signData = queryString.TrimEnd('&');
        var vnpSecureHash = HmacSha512(hashSecret, signData);

        return $"{baseUrl}?{queryString}vnp_SecureHash={vnpSecureHash}";
    }

    public VnPayCallbackResult ProcessCallback(IQueryCollection query)
    {
        var result = new VnPayCallbackResult();
        var hashSecret = configuration["VnPay:HashSecret"] ?? "";

        var vnpParams = new SortedList<string, string>(new VnPayCompare());
        foreach (var (key, value) in query)
        {
            if (!string.IsNullOrEmpty(key) && key.StartsWith("vnp_", StringComparison.Ordinal))
            {
                vnpParams.Add(key, value.ToString());
            }
        }

        var vnpSecureHash = query["vnp_SecureHash"].FirstOrDefault();
        vnpParams.Remove("vnp_SecureHash");
        vnpParams.Remove("vnp_SecureHashType");

        var signBuilder = new StringBuilder();
        foreach (var kv in vnpParams)
        {
            if (!string.IsNullOrEmpty(kv.Value))
            {
                signBuilder.Append(WebUtility.UrlEncode(kv.Key) + "=" + WebUtility.UrlEncode(kv.Value) + "&");
            }
        }

        var signData = signBuilder.ToString().TrimEnd('&');
        var checkSum = HmacSha512(hashSecret, signData);

        result.IsValidSignature = !string.IsNullOrEmpty(vnpSecureHash)
            && checkSum.Equals(vnpSecureHash, StringComparison.OrdinalIgnoreCase);

        result.TxnRef = query["vnp_TxnRef"].FirstOrDefault() ?? string.Empty;
        result.TransactionId = query["vnp_TransactionNo"].FirstOrDefault();
        result.ResponseCode = query["vnp_ResponseCode"].FirstOrDefault();
        result.BankCode = query["vnp_BankCode"].FirstOrDefault();
        if (long.TryParse(query["vnp_Amount"].FirstOrDefault(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var amt))
            result.AmountVndTimes100 = amt;

        result.IsSuccess = result.IsValidSignature && result.ResponseCode == "00";
        result.Message = result.IsSuccess
            ? "Thanh toán VNPay thành công!"
            : (!result.IsValidSignature
                ? "Chữ ký VNPay không hợp lệ."
                : $"Thanh toán VNPay thất bại (Mã lỗi: {result.ResponseCode}).");

        return result;
    }

    private static string GetIpAddress(HttpContext context)
    {
        var ip = context.Connection.RemoteIpAddress?.ToString();
        if (string.IsNullOrEmpty(ip) || ip == "::1")
            return "127.0.0.1";
        return ip;
    }

    public static string HmacSha512(string key, string inputData)
    {
        var hash = new StringBuilder();
        var keyBytes = Encoding.UTF8.GetBytes(key);
        var messageBytes = Encoding.UTF8.GetBytes(inputData);
        using var hmac = new HMACSHA512(keyBytes);
        var hashValue = hmac.ComputeHash(messageBytes);
        foreach (var b in hashValue)
        {
            hash.Append(b.ToString("x2"));
        }
        return hash.ToString();
    }

    private sealed class VnPayCompare : IComparer<string>
    {
        public int Compare(string? x, string? y)
        {
            if (x == y) return 0;
            if (x == null) return -1;
            if (y == null) return 1;
            return string.CompareOrdinal(x, y);
        }
    }
}
