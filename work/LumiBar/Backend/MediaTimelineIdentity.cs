namespace LumiBar;

internal readonly record struct MediaTimelineReading(double Duration,double Position,DateTimeOffset Updated,bool Playing=false,double PlaybackRate=1)
{
    internal bool HasDuration=>double.IsFinite(Duration)&&Duration>0;
    internal bool HasPosition=>double.IsFinite(Position)&&Position>=0;
    internal bool HasClock=>Updated.Year>=2000;
}

internal enum MediaTimelineStatus
{
    MissingDuration,PreviousClock,ProvisionalClock,OutOfOrder,Stabilizing,Confirmed,Recovered
}

internal readonly record struct MediaTimelineIdentityResult(double Duration,bool UseTimeline,MediaTimelineStatus Status);

internal sealed class MediaTimelineIdentity
{
    private const double DurationJitter=.75;
    private const int NewTrackSettleMs=350,DurationOnlySettleMs=3500,WrapEvidenceMs=1450,FastRetryMs=4000;
    private const int RecoverySamples=3;
    private const double RecoverySpanSeconds=1.5;
    private const int RecoverySpanMs=1000,RecoveryMaxGapMs=5000;
    private MediaTimelineReading _accepted,_previous,_previousCandidate,_beforeWrap;
    private MediaTimelineReading? _candidate;
    private MediaTimelineReading _recoveryFirst,_recoveryLast;
    private MediaTimelineReading? _steadyClock;
    private long _steadySince;
    private int _recoverySamples;
    private double _duration;
    private long _candidateSince,_transitionSince,_wrapSeenAt,_recoveryFirstAt,_recoveryLastAt;
    private bool _waiting,_recovered;
    internal bool IsVerified=>_duration>0&&!_recovered;

    internal static bool SameDuration(double first,double second)=>double.IsFinite(first)&&first>0&&
        double.IsFinite(second)&&second>0&&Math.Abs(first-second)<=DurationJitter;

    internal bool ShouldRetrySoon(long now)=>
        _candidate!=null&&now-_candidateSince<FastRetryMs||_waiting&&now-_transitionSince<FastRetryMs;

    internal MediaTimelineIdentityResult Read(bool sameSession,bool sameMetadata,MediaTimelineReading reading,long now)
    {
        if(!sameSession)Reset();
        if(!sameSession||!sameMetadata)
        {
            // Duration and metadata arrive in separate notifications. A changed title
            // can still carry the last accepted timeline, or a candidate from a fast skip.
            if(_duration>0)
            {
                if(_recovered){_previousCandidate=_accepted;_previous=default;}
                else
                {
                    _previous=_beforeWrap.HasDuration&&now-_wrapSeenAt<=WrapEvidenceMs?_beforeWrap:_accepted;
                    _previousCandidate=default;
                }
            }
            else
            {
                _previous=default;
                if(_candidate is {} candidate)_previousCandidate=candidate;
            }
            _accepted=_beforeWrap=default;
            _duration=0;
            _recovered=false;
            _candidate=null;
            ResetRecovery();
            _waiting=true;
            _transitionSince=now;
        }

        if(!reading.HasDuration)
        {
            _candidate=null;
            ResetRecovery();
            return new(_duration,false,MediaTimelineStatus.MissingDuration);
        }
        if(SameDuration(_duration,reading.Duration))
        {
            _candidate=null;
            if(Older(reading,_accepted))return new(_duration,false,MediaTimelineStatus.OutOfOrder);
            if(_accepted.HasPosition&&reading.HasPosition&&
                _accepted.Position>=Math.Max(8,_duration-8)&&reading.Position<=3)
            {
                // Some players wrap to the next track's clock before its title.
                // Keep the pre-wrap position briefly as evidence for that switch.
                _beforeWrap=_accepted;
                _wrapSeenAt=now;
            }
            _accepted=reading;
            return new(_duration,reading.HasPosition,_recovered?MediaTimelineStatus.Recovered:MediaTimelineStatus.Confirmed);
        }

        if(_waiting&&!FreshForNewTitle(reading,_previous))
        {
            _candidate=null;
            ResetRecovery();
            return new(_duration,false,MediaTimelineStatus.PreviousClock);
        }
        if(_waiting&&NeedsProvisionalProof(reading,_previousCandidate))
        {
            _candidate=null;
            // A rapid skip can deliver the new timeline while its title still
            // belongs to the previous read. A provisional clock does not have
            // the same authority as a confirmed previous recording.
            return ObserveProvisionalClock(reading,now)
                ?Accept(reading,reading.Duration,MediaTimelineStatus.Recovered)
                :new(_duration,false,MediaTimelineStatus.ProvisionalClock);
        }
        ResetRecovery();
        if(!_waiting&&Older(reading,_accepted))
        {
            _candidate=null;
            return new(_duration,false,MediaTimelineStatus.OutOfOrder);
        }

        if(_candidate is not {} sample||!SameDuration(sample.Duration,reading.Duration)||Older(reading,sample))
        {
            _candidate=reading;
            _candidateSince=now;
            return new(_duration,false,MediaTimelineStatus.Stabilizing);
        }

        // Windows delivers the timeline and metadata independently. A new
        // duration alone must not replace the outgoing title's confirmed clock.
        var settleFor=_duration>0?DurationOnlySettleMs:NewTrackSettleMs;
        if(now-_candidateSince<settleFor)return new(_duration,false,MediaTimelineStatus.Stabilizing);
        return Accept(reading,sample.Duration,MediaTimelineStatus.Confirmed);
    }

    private MediaTimelineIdentityResult Accept(MediaTimelineReading reading,double duration,MediaTimelineStatus status)
    {
        _accepted=reading;
        _duration=duration;
        _recovered=status==MediaTimelineStatus.Recovered;
        _candidate=null;
        _waiting=false;
        ResetRecovery();
        return new(duration,reading.HasPosition,status);
    }

    private bool ObserveProvisionalClock(MediaTimelineReading reading,long now)
    {
        if(!reading.Playing||!reading.HasPosition||reading.Position>reading.Duration||
            !reading.HasClock||!_previousCandidate.HasClock||reading.Updated<_previousCandidate.Updated)
        {
            ResetRecovery();
            return false;
        }
        if(_steadyClock is not {} steady||steady!=reading){_steadyClock=reading;_steadySince=now;}
        var stableEventClock=now-_steadySince>=3500;
        // An unchanged event timestamp is valid for display after the bounded
        // hold, but it must not count as one of the advancing-clock samples.
        if(reading.Updated==_previousCandidate.Updated)
        {
            _recoverySamples=0;
            return stableEventClock;
        }
        if(_recoverySamples>0&&now-_recoveryLastAt<=RecoveryMaxGapMs&&
            SameDuration(reading.Duration,_recoveryFirst.Duration))
        {
            var elapsed=(reading.Updated-_recoveryLast.Updated).TotalSeconds;
            var advanced=reading.Position-_recoveryLast.Position;
            if(elapsed==0&&advanced==0)
            {
                // GSMTC is often event-driven: its timestamp can remain unchanged
                // for a whole song. Allow a bounded, stable playing snapshot to
                // recover display, while keeping it unverified for persistence.
                return stableEventClock;
            }
            var expected=elapsed*_recoveryLast.PlaybackRate;
            if(elapsed is >0 and <=5&&advanced>.04&&Math.Abs(advanced-expected)<=Math.Max(.25,expected*.25))
            {
                _recoveryLast=reading;
                _recoveryLastAt=now;
                _recoverySamples++;
                return _recoverySamples>=RecoverySamples&&now-_recoveryFirstAt>=RecoverySpanMs&&
                    (reading.Updated-_recoveryFirst.Updated).TotalSeconds>=RecoverySpanSeconds;
            }
        }
        _recoveryFirst=_recoveryLast=reading;
        _recoveryFirstAt=_recoveryLastAt=now;
        _recoverySamples=1;
        return false;
    }

    private void ResetRecovery()
    {
        _recoveryFirst=_recoveryLast=default;
        _steadyClock=null;
        _recoverySamples=0;
    }

    internal void Reset()
    {
        _accepted=_previous=_previousCandidate=_beforeWrap=default;
        _candidate=null;
        _duration=0;
        _recovered=false;
        ResetRecovery();
        _waiting=false;
    }

    private static bool Older(MediaTimelineReading current,MediaTimelineReading prior)=>
        current.HasClock&&prior.HasClock&&current.Updated<prior.Updated;

    private static bool NeedsProvisionalProof(MediaTimelineReading current,MediaTimelineReading prior)=>
        Older(current,prior)||SameDuration(current.Duration,prior.Duration)&&
        (!current.HasPosition||!prior.HasPosition||current.Position+.75>=prior.Position);

    private static bool FreshForNewTitle(MediaTimelineReading current,MediaTimelineReading prior)
    {
        if(!prior.HasDuration)return true;
        if(Older(current,prior))return false;
        if(!SameDuration(current.Duration,prior.Duration))return true;
        if(!current.HasPosition)return false;
        var newerClock=current.HasClock&&prior.HasClock&&current.Updated>prior.Updated;
        if(!prior.HasPosition)return newerClock;

        // Same-length tracks can restart at the beginning or resume before the
        // first read. A newer clock alone could still be the previous song advancing.
        if(current.Position+.75<prior.Position)return true;
        if(!newerClock)return false;
        if(current.Position<=.5&&prior.Position<=.5)return true;
        if(Math.Abs(current.Position-prior.Position)<=.15)return false;

        var previousPosition=MediaRules.Position(prior.Position,prior.Duration,prior.Playing,prior.PlaybackRate,
            prior.Updated,current.Updated);
        return Math.Abs(current.Position-previousPosition)>=.9;
    }
}
