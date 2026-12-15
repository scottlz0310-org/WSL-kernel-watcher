// <copyright file="ReviewNotificationCoordinatorTests.cs" company="PlaceholderCompany">
// Copyright (c) PlaceholderCompany. All rights reserved.
// </copyright>

using FluentAssertions;
using SquirrelNotifier.WinUI3.Models;
using SquirrelNotifier.WinUI3.Services;

namespace SquirrelNotifier.WinUI3.Tests.Services;

public sealed class ReviewNotificationCoordinatorTests
{
    [Fact]
    public void Show_ShouldUseBalloonBeforePopupIsAttached()
    {
        NotificationRecorder recorder = new();
        ReviewNotificationCoordinator coordinator = recorder.CreateCoordinator();
        ReviewEvent reviewEvent = CreateReviewEvent();

        coordinator.Show(reviewEvent, isAutoStarted: false);

        recorder.PopupEvents.Should().BeEmpty();
        recorder.BalloonEvents.Should().ContainSingle()
            .Which.Should().Be((reviewEvent, false, null));
        recorder.Logs.Should().BeEmpty();
    }

    // 保留理由は、ポップアップとバルーンのどちらでも同じ文言規則で表示できるよう素通しする（#340）
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Show_ShouldPassHoldReasonThrough(bool popupAttached)
    {
        NotificationRecorder recorder = new();
        ReviewNotificationCoordinator coordinator = recorder.CreateCoordinator();
        ReviewEvent reviewEvent = CreateReviewEvent();
        if (popupAttached)
        {
            coordinator.AttachPopup(() => recorder.Attached = true);
        }

        coordinator.Show(reviewEvent, isAutoStarted: false, statusNote: "Auto-Pause 中");

        List<(ReviewEvent ReviewEvent, bool IsAutoStarted, string? HoldReason)> target =
            popupAttached ? recorder.PopupEvents : recorder.BalloonEvents;
        target.Should().ContainSingle().Which.Should().Be((reviewEvent, false, "Auto-Pause 中"));
    }

    [Fact]
    public void AttachPopup_ShouldMarkPopupAvailableWhenAttachmentSucceeds()
    {
        NotificationRecorder recorder = new();
        ReviewNotificationCoordinator coordinator = recorder.CreateCoordinator();
        ReviewEvent reviewEvent = CreateReviewEvent();

        coordinator.AttachPopup(() => recorder.Attached = true);
        coordinator.Show(reviewEvent, isAutoStarted: true);

        recorder.Attached.Should().BeTrue();
        recorder.PopupEvents.Should().ContainSingle()
            .Which.Should().Be((reviewEvent, true, null));
        recorder.BalloonEvents.Should().BeEmpty();
    }

    [Fact]
    public void AttachPopup_ShouldFallbackWhenAttachmentFails()
    {
        NotificationRecorder recorder = new();
        ReviewNotificationCoordinator coordinator = recorder.CreateCoordinator();
        ReviewEvent reviewEvent = CreateReviewEvent();

        coordinator.AttachPopup(() => throw new InvalidOperationException("popup unavailable"));
        coordinator.Show(reviewEvent, isAutoStarted: false);

        recorder.PopupEvents.Should().BeEmpty();
        recorder.BalloonEvents.Should().ContainSingle()
            .Which.Should().Be((reviewEvent, false, null));
        recorder.Logs.Should().ContainSingle()
            .Which.Should().Contain("Failed to attach tray popup: popup unavailable");
    }

    [Fact]
    public void Show_ShouldFallbackAndLogWhenPopupFails()
    {
        NotificationRecorder recorder = new()
        {
            ThrowOnPopup = true,
        };
        ReviewNotificationCoordinator coordinator = recorder.CreateCoordinator();
        ReviewEvent reviewEvent = CreateReviewEvent();
        coordinator.AttachPopup(() => recorder.Attached = true);

        coordinator.Show(reviewEvent, isAutoStarted: true);

        recorder.PopupEvents.Should().ContainSingle();
        recorder.BalloonEvents.Should().ContainSingle()
            .Which.Should().Be((reviewEvent, true, null));
        recorder.Logs.Should().ContainSingle()
            .Which.Should().Contain("Failed to show review popup: popup unavailable");
    }

    [Fact]
    public void ShowFallback_ShouldAlwaysUseBalloon()
    {
        NotificationRecorder recorder = new();
        ReviewNotificationCoordinator coordinator = recorder.CreateCoordinator();
        ReviewEvent reviewEvent = CreateReviewEvent();
        coordinator.AttachPopup(() => recorder.Attached = true);

        coordinator.ShowFallback(reviewEvent, isAutoStarted: false);

        recorder.PopupEvents.Should().BeEmpty();
        recorder.BalloonEvents.Should().ContainSingle()
            .Which.Should().Be((reviewEvent, false, null));
    }

    [Fact]
    public void Show_ShouldLogWhenPopupAndFallbackBothFailWithoutThrowing()
    {
        NotificationRecorder recorder = new()
        {
            ThrowOnPopup = true,
            ThrowOnBalloon = true,
        };
        ReviewNotificationCoordinator coordinator = recorder.CreateCoordinator();
        coordinator.AttachPopup(() => recorder.Attached = true);

        Action act = () => coordinator.Show(CreateReviewEvent(), isAutoStarted: false);

        act.Should().NotThrow();
        recorder.Logs.Should().HaveCount(2);
        recorder.Logs[0].Should().Contain("Failed to show review popup: popup unavailable");
        recorder.Logs[1].Should().Contain("Failed to show fallback review notification: balloon unavailable");
    }

    [Fact]
    public void Show_ShouldLogWhenFallbackFailsBeforePopupIsAttachedWithoutThrowing()
    {
        NotificationRecorder recorder = new() { ThrowOnBalloon = true };
        ReviewNotificationCoordinator coordinator = recorder.CreateCoordinator();

        Action act = () => coordinator.Show(CreateReviewEvent(), isAutoStarted: false);

        act.Should().NotThrow();
        recorder.Logs.Should().ContainSingle()
            .Which.Should().Contain("Failed to show fallback review notification: balloon unavailable");
    }

    [Fact]
    public void ShowFallback_ShouldLogWhenBalloonFailsWithoutThrowing()
    {
        NotificationRecorder recorder = new() { ThrowOnBalloon = true };
        ReviewNotificationCoordinator coordinator = recorder.CreateCoordinator();

        Action act = () => coordinator.ShowFallback(CreateReviewEvent(), isAutoStarted: false);

        act.Should().NotThrow();
        recorder.Logs.Should().ContainSingle()
            .Which.Should().Contain("Failed to show fallback review notification: balloon unavailable");
    }

    [Fact]
    public void CloseIfDisplaying_ShouldClosePopupWhenDisplayedEventMatches()
    {
        NotificationRecorder recorder = new();
        ReviewNotificationCoordinator coordinator = recorder.CreateCoordinator();
        coordinator.AttachPopup(() => recorder.Attached = true);
        coordinator.Show(CreateReviewEvent("evt-1"), isAutoStarted: false);

        coordinator.CloseIfDisplaying("evt-1");
        coordinator.CloseIfDisplaying("evt-1");

        recorder.PopupCloseCount.Should().Be(1);
    }

    [Theory]
    [InlineData("evt-2")]
    [InlineData("")]
    [InlineData("   ")]
    public void CloseIfDisplaying_ShouldNotClosePopupWhenEventIdDoesNotMatchOrIsBlank(string removedEventId)
    {
        NotificationRecorder recorder = new();
        ReviewNotificationCoordinator coordinator = recorder.CreateCoordinator();
        coordinator.AttachPopup(() => recorder.Attached = true);
        coordinator.Show(CreateReviewEvent("evt-1"), isAutoStarted: false);

        coordinator.CloseIfDisplaying(removedEventId);

        recorder.PopupCloseCount.Should().Be(0);
    }

    [Fact]
    public void CloseIfDisplaying_WithMultipleIds_ShouldClosePopupWhenAnyMatches()
    {
        NotificationRecorder recorder = new();
        ReviewNotificationCoordinator coordinator = recorder.CreateCoordinator();
        coordinator.AttachPopup(() => recorder.Attached = true);
        coordinator.Show(CreateReviewEvent("evt-2"), isAutoStarted: true);

        coordinator.CloseIfDisplaying(["evt-1", "evt-2", "evt-3"]);

        recorder.PopupCloseCount.Should().Be(1);
    }

    [Fact]
    public void CloseIfDisplaying_WithMultipleIds_ShouldNotClosePopupWhenNoneMatches()
    {
        NotificationRecorder recorder = new();
        ReviewNotificationCoordinator coordinator = recorder.CreateCoordinator();
        coordinator.AttachPopup(() => recorder.Attached = true);
        coordinator.Show(CreateReviewEvent("evt-2"), isAutoStarted: true);

        coordinator.CloseIfDisplaying(["evt-1", "evt-3"]);

        recorder.PopupCloseCount.Should().Be(0);
    }

    [Fact]
    public void CloseIfDisplaying_ShouldOnlyTrackLatestShownPopupEvent()
    {
        NotificationRecorder recorder = new();
        ReviewNotificationCoordinator coordinator = recorder.CreateCoordinator();
        coordinator.AttachPopup(() => recorder.Attached = true);
        coordinator.Show(CreateReviewEvent("evt-1"), isAutoStarted: false);
        coordinator.Show(CreateReviewEvent("evt-2"), isAutoStarted: false);

        coordinator.CloseIfDisplaying("evt-1");
        recorder.PopupCloseCount.Should().Be(0);

        coordinator.CloseIfDisplaying("evt-2");
        recorder.PopupCloseCount.Should().Be(1);
    }

    [Fact]
    public void ClosePopup_ShouldClearTrackedEventAndInvokeCloseOnce()
    {
        NotificationRecorder recorder = new();
        ReviewNotificationCoordinator coordinator = recorder.CreateCoordinator();
        coordinator.AttachPopup(() => recorder.Attached = true);
        coordinator.Show(CreateReviewEvent("evt-1"), isAutoStarted: false);

        coordinator.ClosePopup();
        coordinator.CloseIfDisplaying("evt-1");

        recorder.PopupCloseCount.Should().Be(1);
    }

    [Fact]
    public void ClosePopup_ShouldNotInvokeCloseBeforePopupIsAttached()
    {
        NotificationRecorder recorder = new();
        ReviewNotificationCoordinator coordinator = recorder.CreateCoordinator();

        coordinator.ClosePopup();

        recorder.PopupCloseCount.Should().Be(0);
    }

    [Fact]
    public void ClosePopup_ShouldLogWithoutThrowingWhenCloseFails()
    {
        NotificationRecorder recorder = new() { ThrowOnClosePopup = true };
        ReviewNotificationCoordinator coordinator = recorder.CreateCoordinator();
        coordinator.AttachPopup(() => recorder.Attached = true);
        coordinator.Show(CreateReviewEvent("evt-1"), isAutoStarted: false);

        Action act = () => coordinator.CloseIfDisplaying("evt-1");

        act.Should().NotThrow();
        recorder.PopupCloseCount.Should().Be(1);
        recorder.Logs.Should().ContainSingle()
            .Which.Should().Contain("Failed to close review popup: close unavailable");
    }

    [Fact]
    public void Show_WhenPopupFails_ShouldClearPreviousTrackedEvent()
    {
        NotificationRecorder recorder = new();
        ReviewNotificationCoordinator coordinator = recorder.CreateCoordinator();
        coordinator.AttachPopup(() => recorder.Attached = true);
        coordinator.Show(CreateReviewEvent("evt-1"), isAutoStarted: false);

        recorder.ThrowOnPopup = true;
        coordinator.Show(CreateReviewEvent("evt-2"), isAutoStarted: false);
        coordinator.CloseIfDisplaying("evt-1");
        coordinator.CloseIfDisplaying("evt-2");

        recorder.PopupCloseCount.Should().Be(0);
    }

    private static ReviewEvent CreateReviewEvent(string eventId = "evt-310")
        => new()
        {
            EventId = eventId,
            Repository = "scottlz0310/squirrel-notifier",
            PrNumber = 310,
            Reason = "opened",
        };

    private sealed class NotificationRecorder
    {
        public bool Attached { get; set; }

        public bool ThrowOnPopup { get; set; }

        public bool ThrowOnClosePopup { get; init; }

        public bool ThrowOnBalloon { get; init; }

        public int PopupCloseCount { get; private set; }

        public List<(ReviewEvent ReviewEvent, bool IsAutoStarted, string? HoldReason)> PopupEvents { get; } = [];

        public List<(ReviewEvent ReviewEvent, bool IsAutoStarted, string? HoldReason)> BalloonEvents { get; } = [];

        public List<string> Logs { get; } = [];

        public ReviewNotificationCoordinator CreateCoordinator()
            => new(
                (reviewEvent, isAutoStarted, holdReason) =>
                {
                    PopupEvents.Add((reviewEvent, isAutoStarted, holdReason));
                    if (ThrowOnPopup)
                    {
                        throw new InvalidOperationException("popup unavailable");
                    }
                },
                () =>
                {
                    PopupCloseCount++;
                    if (ThrowOnClosePopup)
                    {
                        throw new InvalidOperationException("close unavailable");
                    }
                },
                (reviewEvent, isAutoStarted, holdReason) =>
                {
                    BalloonEvents.Add((reviewEvent, isAutoStarted, holdReason));
                    if (ThrowOnBalloon)
                    {
                        throw new InvalidOperationException("balloon unavailable");
                    }
                },
                message =>
                {
                    Logs.Add(message);
                    return Task.CompletedTask;
                });
    }
}
