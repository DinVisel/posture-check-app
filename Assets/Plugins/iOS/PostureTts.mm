// Text-to-speech for lines without a recording (see AudioPlayer.cs / TextToSpeech.cs).
#import <AVFoundation/AVFoundation.h>

static AVSpeechSynthesizer* s_Synth = nil;

extern "C"
{
    void PostureTts_Speak(const char* text, const char* language, float rate, float pitch, float volume)
    {
        if (text == NULL) return;
        if (s_Synth == nil)
        {
            s_Synth = [[AVSpeechSynthesizer alloc] init];
            // Speak even with the silent switch on, mixed with the app's other sounds.
            [[AVAudioSession sharedInstance] setCategory:AVAudioSessionCategoryPlayback
                                             withOptions:AVAudioSessionCategoryOptionMixWithOthers
                                                   error:nil];
        }
        [s_Synth stopSpeakingAtBoundary:AVSpeechBoundaryImmediate];

        AVSpeechUtterance* u = [AVSpeechUtterance speechUtteranceWithString:[NSString stringWithUTF8String:text]];
        if (language != NULL)
        {
            AVSpeechSynthesisVoice* voice = [AVSpeechSynthesisVoice voiceWithLanguage:[NSString stringWithUTF8String:language]];
            if (voice != nil) u.voice = voice;
        }
        float r = AVSpeechUtteranceDefaultSpeechRate * rate;
        u.rate = MAX(AVSpeechUtteranceMinimumSpeechRate, MIN(AVSpeechUtteranceMaximumSpeechRate, r));
        u.pitchMultiplier = MAX(0.5f, MIN(2.0f, pitch));
        u.volume = MAX(0.0f, MIN(1.0f, volume));
        [s_Synth speakUtterance:u];
    }

    void PostureTts_Stop()
    {
        if (s_Synth != nil) [s_Synth stopSpeakingAtBoundary:AVSpeechBoundaryImmediate];
    }

    bool PostureTts_IsSpeaking()
    {
        return s_Synth != nil && s_Synth.speaking;
    }
}
