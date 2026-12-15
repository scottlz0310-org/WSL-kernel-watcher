// <copyright file="ReviewNotificationCoordinator.cs" company="PlaceholderCompany">
// Copyright (c) PlaceholderCompany. All rights reserved.
// </copyright>

using SquirrelNotifier.WinUI3.Models;

namespace SquirrelNotifier.WinUI3.Services;

/// <summary>
/// レビュー通知の表示経路と、ポップアップ失敗時のフォールバックを管理する.
/// </summary>
internal sealed class ReviewNotificationCoordinator
{
    private readonly Action<ReviewEvent, bool, string?> _showPopup;
    private readonly Action _closePopup;
    private readonly Action<ReviewEvent, bool, string?> _showBalloon;
    private readonly Func<string, Task> _writeLogAsync;
    private bool _isPopupAvailable;
    private string? _displayedPopupEventId;

    internal ReviewNotificationCoordinator(
        Action<ReviewEvent, bool, string?> showPopup,
        Action closePopup,
        Action<ReviewEvent, bool, string?> showBalloon,
        Func<string, Task> writeLogAsync)
    {
        ArgumentNullException.ThrowIfNull(showPopup);
        ArgumentNullException.ThrowIfNull(closePopup);
        ArgumentNullException.ThrowIfNull(showBalloon);
        ArgumentNullException.ThrowIfNull(writeLogAsync);
        _showPopup = showPopup;
        _closePopup = closePopup;
        _showBalloon = showBalloon;
        _writeLogAsync = writeLogAsync;
    }

    public void AttachPopup(Action attachPopup)
    {
        ArgumentNullException.ThrowIfNull(attachPopup);

        try
        {
            attachPopup();
            _isPopupAvailable = true;
        }
        catch (Exception ex)
        {
            _isPopupAvailable = false;
            _displayedPopupEventId = null;
            _ = _writeLogAsync(
                $"[UI] Failed to attach tray popup: {ex.Message}. レビュー通知はバルーン通知で表示します。");
        }
    }

    public void Show(ReviewEvent reviewEvent, bool isAutoStarted, string? statusNote = null)
    {
        ArgumentNullException.ThrowIfNull(reviewEvent);

        if (!_isPopupAvailable)
        {
            TryShowFallback(reviewEvent, isAutoStarted, statusNote);
            return;
        }

        try
        {
            _showPopup(reviewEvent, isAutoStarted, statusNote);
            _displayedPopupEventId = string.IsNullOrWhiteSpace(reviewEvent.EventId)
                ? null
                : reviewEvent.EventId;
        }
        catch (Exception ex)
        {
            _displayedPopupEventId = null;
            _ = _writeLogAsync(
                $"[UI] Failed to show review popup: {ex.Message}");
            TryShowFallback(reviewEvent, isAutoStarted, statusNote);
        }
    }

    public void ShowFallback(ReviewEvent reviewEvent, bool isAutoStarted, string? statusNote = null)
    {
        ArgumentNullException.ThrowIfNull(reviewEvent);
        TryShowFallback(reviewEvent, isAutoStarted, statusNote);
    }

    /// <summary>
    /// 表示中のトレイポップアップを閉じ、表示対象イベントの追跡を解除する.
    /// </summary>
    public void ClosePopup()
    {
        _displayedPopupEventId = null;
        if (!_isPopupAvailable)
        {
            return;
        }

        try
        {
            _closePopup();
        }
        catch (Exception ex)
        {
            _ = _writeLogAsync($"[UI] Failed to close review popup: {ex.Message}");
        }
    }

    /// <summary>
    /// 指定したイベントをトレイポップアップで表示中であれば閉じる.
    /// </summary>
    /// <param name="eventId">一覧から削除されたレビューイベント ID.</param>
    public void CloseIfDisplaying(string eventId)
    {
        if (string.IsNullOrWhiteSpace(eventId)
            || !string.Equals(_displayedPopupEventId, eventId, StringComparison.Ordinal))
        {
            return;
        }

        ClosePopup();
    }

    /// <summary>
    /// 指定したいずれかのイベントをトレイポップアップで表示中であれば閉じる.
    /// </summary>
    /// <param name="eventIds">一覧から自動削除されたレビューイベント ID 一覧.</param>
    public void CloseIfDisplaying(IEnumerable<string> eventIds)
    {
        ArgumentNullException.ThrowIfNull(eventIds);

        if (_displayedPopupEventId is null)
        {
            return;
        }

        foreach (string eventId in eventIds)
        {
            if (string.Equals(_displayedPopupEventId, eventId, StringComparison.Ordinal))
            {
                ClosePopup();
                return;
            }
        }
    }

    private void TryShowFallback(ReviewEvent reviewEvent, bool isAutoStarted, string? statusNote)
    {
        try
        {
            _showBalloon(reviewEvent, isAutoStarted, statusNote);
        }
        catch (Exception ex)
        {
            _ = _writeLogAsync($"[UI] Failed to show fallback review notification: {ex.Message}");
        }
    }
}
