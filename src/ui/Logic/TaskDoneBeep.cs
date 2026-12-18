using System;
using System.Media;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;
using Nikse.SubtitleEdit.Core.Common;

namespace Nikse.SubtitleEdit.Logic
{
    /// <summary>
    /// Plays the "task done" beep (batch audio-to-text, single file audio-to-text, batch convert, OCR, etc.).
    /// The Windows system beep has no volume control, so a short generated tone is used instead -
    /// the volume is applied to the samples, which also keeps the Windows volume of other apps untouched.
    /// </summary>
    public static class TaskDoneBeep
    {
        private const int SampleRate = 44100;
        private const double PeakAmplitude = 0.9;

        // Keep a reference to the player until playback has stopped, so the garbage collector
        // cannot finalize it while the beep is playing.
        private static WaveOutEvent _waveOut;

        /// <summary>
        /// Plays a short two-tone beep - respects Settings - Tools - "Beep when a task is done" and "Beep volume".
        /// </summary>
        public static void Play()
        {
            var tools = Configuration.Settings.Tools;
            if (!tools.BeepOnTaskDone)
            {
                return;
            }

            var volume = Math.Max(0, Math.Min(100, tools.BeepVolume)) / 100.0;
            if (volume <= 0)
            {
                return;
            }

            if (!Configuration.IsRunningOnWindows)
            {
                SystemSounds.Beep.Play();
                return;
            }

            try
            {
                var waveOut = new WaveOutEvent { DesiredLatency = 100 };
                _waveOut = waveOut;
                waveOut.PlaybackStopped += (sender, args) =>
                {
                    if (args.Exception != null)
                    {
                        SeLogger.Error(args.Exception, "TaskDoneBeep: playback stopped with error");
                    }

                    if (ReferenceEquals(_waveOut, sender))
                    {
                        _waveOut = null;
                    }

                    ((WaveOutEvent)sender).Dispose();
                };
                waveOut.Init(new SampleToWaveProvider16(new BeepSampleProvider(volume)));
                waveOut.Play();
                if (waveOut.PlaybackState != PlaybackState.Playing)
                {
                    SeLogger.Error($"TaskDoneBeep: unexpected playback state '{waveOut.PlaybackState}' (volume {tools.BeepVolume})");
                }
            }
            catch (Exception exception)
            {
                // no audio device available - fall back to the (uncontrolled volume) system beep
                SeLogger.Error(exception, "TaskDoneBeep");
                SystemSounds.Beep.Play();
            }
        }

        /// <summary>
        /// Renders the beep tone once (two short notes) - the volume is applied to the samples.
        /// </summary>
        private class BeepSampleProvider : ISampleProvider
        {
            private readonly float[] _samples;
            private int _position;

            public BeepSampleProvider(double volume)
            {
                WaveFormat = WaveFormat.CreateIeeeFloatWaveFormat(SampleRate, 1);
                _samples = Render(volume);
            }

            public WaveFormat WaveFormat { get; }

            public int Read(float[] buffer, int offset, int count)
            {
                var samplesToCopy = Math.Min(count, _samples.Length - _position);
                Array.Copy(_samples, _position, buffer, offset, samplesToCopy);
                _position += samplesToCopy;
                return samplesToCopy;
            }

            private static float[] Render(double volume)
            {
                // 880 Hz note, a short pause and a slightly higher 1175 Hz note
                var noteA = RenderNote(880, 90, volume);
                var pause = new float[(int)(SampleRate * 0.04)];
                var noteB = RenderNote(1175, 130, volume);

                var samples = new float[noteA.Length + pause.Length + noteB.Length];
                noteA.CopyTo(samples, 0);
                pause.CopyTo(samples, noteA.Length);
                noteB.CopyTo(samples, noteA.Length + pause.Length);
                return samples;
            }

            private static float[] RenderNote(double frequency, int durationMilliseconds, double volume)
            {
                var sampleCount = (int)(SampleRate * durationMilliseconds / 1000.0);
                var fadeSampleCount = Math.Max(1, (int)(SampleRate * 0.008)); // avoid clicks
                var angularStep = 2 * Math.PI * frequency / SampleRate;
                var amplitude = PeakAmplitude * volume;
                var samples = new float[sampleCount];
                for (var i = 0; i < sampleCount; i++)
                {
                    var fade = Math.Min(1.0, Math.Min(i, sampleCount - i - 1) / (double)fadeSampleCount);
                    samples[i] = (float)(Math.Sin(angularStep * i) * amplitude * fade);
                }

                return samples;
            }
        }
    }
}
