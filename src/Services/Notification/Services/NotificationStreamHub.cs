using System.Collections.Concurrent;
using System.Threading.Channels;

namespace EVCharge.Notification.Services;

public record NotificationPushPayload(long MaThongBao, string LoaiSuKien, string TieuDe, string NoiDung, long? MaThamChieu, DateTime ThoiGianTao);

/// <summary>Phát thông báo thời gian thực tới client qua Server-Sent Events (SSE).</summary>
public class NotificationStreamHub
{
    private readonly ConcurrentDictionary<long, ConcurrentDictionary<Guid, Channel<NotificationPushPayload>>> _subs = new();

    public (Guid Id, ChannelReader<NotificationPushPayload> Reader) Subscribe(long maTaiKhoan)
    {
        var id = Guid.NewGuid();
        var channel = Channel.CreateBounded<NotificationPushPayload>(new BoundedChannelOptions(50)
        {
            FullMode = BoundedChannelFullMode.DropOldest
        });
        var userSubs = _subs.GetOrAdd(maTaiKhoan, _ => new ConcurrentDictionary<Guid, Channel<NotificationPushPayload>>());
        userSubs[id] = channel;
        return (id, channel.Reader);
    }

    public void Unsubscribe(long maTaiKhoan, Guid id)
    {
        if (_subs.TryGetValue(maTaiKhoan, out var userSubs) && userSubs.TryRemove(id, out var ch))
            ch.Writer.TryComplete();
    }

    public void Publish(long maTaiKhoan, NotificationPushPayload payload)
    {
        if (!_subs.TryGetValue(maTaiKhoan, out var userSubs)) return;
        foreach (var ch in userSubs.Values)
            ch.Writer.TryWrite(payload);
    }
}
