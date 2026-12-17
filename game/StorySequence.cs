using System;
using Godot;

public partial class Expedition
{
    const string StorySequencePage = "story-sequence";
    static readonly float[] ShakeOffsets = [-.5f, 0, 1, .5f, -1, 0, .5f];
    Action? _storySequenceContinuation;
    double _storySequenceRemaining, _storySequenceDuration;
    int _storyShakes;
    TextureRect? _shakenWorld;
    bool _storySpinning;
    internal bool StorySpinning => _storySpinning;
    internal void StepStorySequence(double delta) => AdvanceStorySequence(delta);
    Vector2 _spinStartFeet, _spinEndFeet;
    float _spinStartHeading, _spinTotalArc, _spinPitch;

    void StartStorySequence(double duration,int shakes,Action resume)
    {
        _storySpinning=false;
        _storySequenceRemaining=_storySequenceDuration=duration;
        _storySequenceContinuation=resume;
        _storyShakes=shakes;
        _shakenWorld=shakes==0 ? null : InWorld ? _worldImage : InTown ? _townImage : Below ? _downImage : _upImage;
        _followingPointer=false;
        Page=StorySequencePage;
        House.InputEnabled=false;
        _menuButton.Disabled=true;
        UpdateStoryShake(0);
    }

    void StartStorySpin(Vector2I cell,int targetDir,Action resume)
    {
        var world=_world!;
        float targetHeading=targetDir*Mathf.Pi/2f;
        var center=(Vector2)cell+new Vector2(.5f,.5f);
        _spinStartFeet=world.Feet;
        _spinEndFeet=world.CanRestorePose(center,targetHeading,world.Pitch) ? center : world.Feet;
        _spinStartHeading=world.Heading;
        _spinPitch=world.Pitch;
        float remainder=Mathf.PosMod(targetHeading-_spinStartHeading,Mathf.Tau);
        // Rotate at least two full clockwise revolutions plus the delta to the target facing,
        // matching Ambermoon's disorienting spinner traps before decelerating to a stop.
        _spinTotalArc=2f*Mathf.Tau+remainder;
        double duration=0.80+_spinTotalArc/(Mathf.Tau*3.6);
        StartStorySequence(duration,0,()=>
        {
            if (InWorld && _world!=null && _world.Is3D)
                _world.RestorePose(_spinEndFeet,targetHeading,_spinPitch);
            resume();
        });
        _storySpinning=true;
    }

    void AdvanceStorySequence(double delta)
    {
        if (_storySequenceContinuation is not {} resume) return;
        _storySequenceRemaining-=delta;
        if (_storySequenceRemaining>0)
        {
            if (_storySpinning && InWorld && _world!=null && _world.Is3D)
            {
                float t=(float)Math.Clamp(1.0-_storySequenceRemaining/Math.Max(.001,_storySequenceDuration),0.0,1.0);
                float eased=1f-MathF.Pow(1f-t,2.6f);
                float feetT=Mathf.SmoothStep(0f,1f,MathF.Min(1f,t*3f));
                _world.RestorePose(_spinStartFeet.Lerp(_spinEndFeet,feetT),_spinStartHeading+_spinTotalArc*eased,_spinPitch);
            }
            else UpdateStoryShake((int)((_storySequenceDuration-_storySequenceRemaining)*10));
            return;
        }
        CancelStorySequence();
        _awaitNeutral=MovingKeyHeld();
        House.InputEnabled=AtHouse && !_awaitNeutral;
        UpdatePointer();
        resume();
    }

    void UpdateStoryShake(int step)
    {
        if (_shakenWorld==null) return;
        float offset=step+1<_storyShakes ? ShakeOffsets[step%ShakeOffsets.Length]*(3f/200)*Size.Y : 0;
        _shakenWorld.OffsetTop=_shakenWorld.OffsetBottom=offset;
    }

    void CancelStorySequence()
    {
        if (_shakenWorld!=null) _shakenWorld.OffsetTop=_shakenWorld.OffsetBottom=0;
        _shakenWorld=null;
        _storySpinning=false;
        _storySequenceContinuation=null;
        if (Page!=StorySequencePage) return;
        Page="";
        _menuButton.Disabled=false;
    }
}
