namespace LumiBar;

internal readonly record struct MediaTimelineReading(double Duration,double Position,DateTimeOffset Updated,bool Playing=false,double PlaybackRate=1)
{
    internal bool HasDuration=>double.IsFinite(Duration)&&Duration>0;
    internal bool HasPosition=>double.IsFinite(Position)&&Position>=0;
    internal bool HasClock=>Updated.Year>=2000;
}

internal readonly record struct MediaTimelineIdentityResult(double Duration,bool UseTimeline);

internal sealed class MediaTimelineIdentity
{
    private const double DurationJitter=.75;
    private const int NewTrackSettleMs=350,DurationOnlySettleMs=1450,FastRetryMs=3000;
    private MediaTimelineReading _accepted,_previous,_previousCandidate,_beforeWrap;
    private MediaTimelineReading? _candidate;
    private double _duration;
    private long _candidateSince,_transitionSince,_wrapSeenAt;
    private bool _waiting;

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
                _previous=_beforeWrap.HasDuration&&now-_wrapSeenAt<=DurationOnlySettleMs?_beforeWrap:_accepted;
                _previousCandidate=default;
            }
            else if(_candidate is {} candidate)_previousCandidate=candidate;
            _accepted=_beforeWrap=default;
            _duration=0;
            _candidate=null;
            _waiting=true;
            _transitionSince=now;
        }

        if(!reading.HasDuration)
        {
            _candidate=null;
            return new(_duration,false);
        }
        if(SameDuration(_duration,reading.Duration))
        {
            _candidate=null;
            if(Older(reading,_accepted))return new(_duration,false);
            if(_accepted.HasPosition&&reading.HasPosition&&
                _accepted.Position>=Math.Max(8,_duration-8)&&reading.Position<=3)
            {
                // Some players wrap to the next track's clock before its title.
                // Keep the pre-wrap position briefly as evidence for that switch.
                _beforeWrap=_accepted;
                _wrapSeenAt=now;
            }
            _accepted=reading;
            return new(_duration,reading.HasPosition);
        }

        if(_waiting&&(!FreshForNewTitle(reading,_previous)||!FreshForNewTitle(reading,_previousCandidate))||
            !_waiting&&Older(reading,_accepted))
        {
            _candidate=null;
            return new(_duration,false);
        }

        if(_candidate is not {} sample||!SameDuration(sample.Duration,reading.Duration)||Older(reading,sample))
        {
            _candidate=reading;
            _candidateSince=now;
            return new(_duration,false);
        }

        var settleFor=_duration>0?DurationOnlySettleMs:NewTrackSettleMs;
        if(now-_candidateSince<settleFor)return new(_duration,false);
        _accepted=reading;
        _duration=sample.Duration;
        _candidate=null;
        _waiting=false;
        return new(_duration,reading.HasPosition);
    }

    internal void Reset()
    {
        _accepted=_previous=_previousCandidate=_beforeWrap=default;
        _candidate=null;
        _duration=0;
        _waiting=false;
    }

    private static bool Older(MediaTimelineReading current,MediaTimelineReading prior)=>
        current.HasClock&&prior.HasClock&&current.Updated<prior.Updated;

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
