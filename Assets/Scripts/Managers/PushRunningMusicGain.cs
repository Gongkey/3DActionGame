using UnityEngine;

namespace NeonArcade
{
    // Apply gain only on the music source, including the top of the volume slider.
    internal sealed class PushRunningMusicGain : MonoBehaviour
    {
        void OnAudioFilterRead(float[] samples,int channels)
        {
            for(int i=0;i<samples.Length;i++)samples[i]*=1.5f;
        }
    }
}
