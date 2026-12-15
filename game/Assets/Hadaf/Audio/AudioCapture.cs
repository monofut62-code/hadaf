using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Hadaf.Audio
{
    /// Debug: records the final mix heard by the listener to a 16-bit WAV (-audiorecord file), for the level checks.
    /// Writes when the object goes away (the match ends or the player quits).
    public sealed class AudioCapture : MonoBehaviour
    {
        public string Path;
        readonly List<short> _pcm = new List<short>(48000 * 2 * 300);
        int _channels = 2;
        readonly object _lock = new object();

        void OnAudioFilterRead(float[] data, int channels)
        {
            lock (_lock)
            {
                _channels = channels;
                for (int i = 0; i < data.Length; i++) _pcm.Add((short)(Mathf.Clamp(data[i], -1f, 1f) * 32767f));
            }
        }

        public void Save()
        {
            if (string.IsNullOrEmpty(Path)) return;
            short[] pcm; int ch;
            lock (_lock) { pcm = _pcm.ToArray(); ch = _channels; _pcm.Clear(); }
            int rate = AudioSettings.outputSampleRate;
            using (var w = new BinaryWriter(File.Create(Path)))
            {
                w.Write(new[] { 'R', 'I', 'F', 'F' }); w.Write(36 + pcm.Length * 2); w.Write(new[] { 'W', 'A', 'V', 'E' });
                w.Write(new[] { 'f', 'm', 't', ' ' }); w.Write(16); w.Write((short)1); w.Write((short)ch); w.Write(rate);
                w.Write(rate * ch * 2); w.Write((short)(ch * 2)); w.Write((short)16);
                w.Write(new[] { 'd', 'a', 't', 'a' }); w.Write(pcm.Length * 2);
                foreach (var s in pcm) w.Write(s);
            }
            Debug.Log($"HADAF_AUDIO recorded {pcm.Length / Math.Max(1, ch) / (float)rate:F1} s to {System.IO.Path.GetFileName(Path)}");
            Path = null;
        }

        float _saveAt = -1f;
        /// Saves after `seconds` of real time (lets the final whistle finish).
        public void SaveIn(float seconds) => _saveAt = Time.realtimeSinceStartup + seconds;
        void Update() { if (_saveAt > 0f && Time.realtimeSinceStartup >= _saveAt) { _saveAt = -1f; Save(); } }

        void OnApplicationQuit() => Save();
        void OnDestroy() => Save();
    }
}
