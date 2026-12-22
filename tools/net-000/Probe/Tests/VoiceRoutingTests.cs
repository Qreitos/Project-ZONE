using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Photon.Voice;
using POpusCodec.Enums;
using UnityEngine;

namespace Net000.Tests
{
    // The SDK handles framing and encoding. This in-memory transport is the test oracle,
    // not evidence that Photon Cloud enforces the same policy.
    public sealed class VoiceRoutingTests
    {
        private sealed class Peer
        {
            public int Expedition = 1, Frequency = 7, Battery = 10, Generation = 1, Zone;
            public bool Active = true, HasRadio = true, Infected;
            public Vector3 Position;
            public int LocalFrames, RadioFrames;
            public bool RadioReady => HasRadio && !Infected && Battery > 0;
            public int Frames => LocalFrames + RadioFrames;
        }

        private sealed class Transport : IVoiceTransport, Photon.Voice.ILogger
        {
            public readonly Peer Speaker = new Peer();
            public readonly List<Peer> Peers = new List<Peer>();
            public readonly Dictionary<Peer, int> Authorized = new Dictionary<Peer, int>();
            public int NoiseEvents, Encoded;
            public bool RadioPtt;
            public bool DelayFrame;
            public Action DeliverPending;
            public float SignalRange = 80;

            private enum Channel { None, Local, Radio }

            private Channel AllowedChannel(Peer listener, bool radio)
            {
                if (!listener.Active || listener.Expedition != Speaker.Expedition ||
                    !Authorized.TryGetValue(listener, out int generation) ||
                    listener.Generation != generation) return Channel.None;
                float distance = Vector3.Distance(Speaker.Position, listener.Position);
                if (distance <= 25 && listener.Zone == Speaker.Zone) return Channel.Local;
                if (radio && listener.RadioReady && listener.Frequency == Speaker.Frequency
                    && distance <= SignalRange) return Channel.Radio;
                return Channel.None;
            }

            private bool CanTransmit(int generation) =>
                Speaker.Active && Speaker.Generation == generation &&
                Authorized.TryGetValue(Speaker, out int source) && generation == source;

            public void SendFrame(ArraySegment<byte> data, FrameFlags flags, ushort eventNumber,
                byte frameNumber, byte voiceId, int channelId, SendFrameParams requested)
            {
                if (data.Count == 0) return;
                Encoded++;
                int senderGeneration = Speaker.Generation;
                if (!CanTransmit(senderGeneration)) return;
                bool radioRequested = RadioPtt;
                if (DelayFrame)
                {
                    // Retain only metadata, never the Opus buffer.
                    int expedition = Speaker.Expedition;
                    int frequency = Speaker.Frequency;
                    bool radio = radioRequested && Speaker.RadioReady;
                    var recipients = Peers.ToDictionary(peer => peer,
                        peer => (peer.Generation, AllowedChannel(peer, radio)));
                    DeliverPending = () =>
                    {
                        DeliverPending = null;
                        if (Speaker.Expedition == expedition)
                            Route(senderGeneration, radio && frequency == Speaker.Frequency, recipients);
                    };
                    return;
                }
                Route(senderGeneration, radioRequested);
            }

            private void Route(int senderGeneration, bool radioRequested,
                Dictionary<Peer, (int Generation, Channel Channel)> original = null)
            {
                if (!CanTransmit(senderGeneration)) return;
                NoiseEvents++;
                bool radio = radioRequested && Speaker.RadioReady;
                if (radio) Speaker.Battery--;
                foreach (var listener in Peers)
                {
                    var channel = AllowedChannel(listener, radio);
                    if (original != null && (!original.TryGetValue(listener, out var previous) ||
                        previous.Generation != listener.Generation || previous.Channel != channel)) continue;
                    if (channel == Channel.Local) listener.LocalFrames++;
                    else if (channel == Channel.Radio) listener.RadioFrames++;
                }
            }

            public bool IsChannelJoined(int id) => true;
            public int GetPayloadFragmentSize(SendFrameParams parameters) => 0;
            public void SendVoiceInfo(LocalVoice voice, int id, bool echo, int[] targets) { }
            public void SendVoiceRemove(LocalVoice voice, int id, bool echo, int[] targets) { }
            public string ChannelIdStr(int id) => "fixture";
            public string PlayerIdStr(int id) => "fixture";
            public LogLevel Level => LogLevel.Error;
            public void Log(LogLevel level, string format, params object[] args)
            {
                if (level == LogLevel.Error) Assert.Fail("Voice SDK reported an error");
            }
        }

        private Transport transport;
        private VoiceClient client;
        private LocalVoiceAudio<float> voice;
        private float[] signal;

        [SetUp]
        public void SetUp()
        {
            transport = new Transport();
            transport.Authorized[transport.Speaker] = 1;
            client = new VoiceClient(transport, transport);
            var info = VoiceInfo.CreateAudioOpus(SamplingRate.Sampling48000, 1, OpusCodec.FrameDuration.Frame20ms, 24000);
            var options = new VoiceCreateOptions { Encoder = OpusCodec.Factory.CreateEncoder<float[]>(info, transport) };
            voice = client.CreateLocalVoiceAudio<float>(info, new AudioDesc(48000, 1, null), 1, options);
            voice.TransmitEnabled = true;
            signal = Enumerable.Range(0, 960).Select(i => 0.1f * Mathf.Sin(i * Mathf.PI / 48)).ToArray();
        }

        [TearDown]
        public void TearDown() => client?.Dispose();

        private Peer Listen(float distance)
        {
            var peer = new Peer { Position = Vector3.up * distance };
            transport.Peers.Add(peer);
            transport.Authorized[peer] = 1;
            return peer;
        }

        private void Send(bool radio = false)
        {
            int before = transport.Encoded;
            transport.RadioPtt = radio;
            voice.PushData(signal);
            Assert.AreEqual(before + 1, transport.Encoded);
        }

        [Test]
        public void CodecRoundTripsTwoSecondsOfSyntheticAudio() =>
            Assert.Greater(Net000Probe.CodecLoopback(), 0);

        [Test]
        public void LocalBoundaryUsesThreeDimensionsAndNoRadio()
        {
            var permitted = Listen(25);
            var denied = Listen(25.01f);
            var underground = Listen(4);
            underground.Zone = 1;
            Send();
            Assert.AreEqual(1, permitted.LocalFrames);
            Assert.Zero(denied.Frames);
            Assert.Zero(underground.Frames);
            Assert.AreEqual(10, transport.Speaker.Battery);
        }

        [Test]
        public void LocalWinsOverlapAndRadioRechecksRangeAndFrequency()
        {
            var near = Listen(10);
            var far = Listen(60);
            Send(true);
            Assert.AreEqual(1, near.LocalFrames);
            Assert.Zero(near.RadioFrames);
            Assert.AreEqual(1, far.RadioFrames);
            far.Frequency++;
            Send(true);
            far.Frequency--;
            transport.SignalRange = 40;
            Send(true);
            Assert.AreEqual(1, far.Frames);
            Assert.AreEqual(3, transport.NoiseEvents);
        }

        [Test]
        public void DisablingEitherRadioPreservesLocalSpeech()
        {
            var far = Listen(60);
            var near = Listen(2);
            far.HasRadio = false;
            Send(true);
            far.HasRadio = true;
            transport.Speaker.Infected = true;
            Send(true);
            transport.Speaker.Infected = false;
            transport.Speaker.Battery = 1;
            Send(true);
            Send(true);
            Assert.Zero(transport.Speaker.Battery);
            Assert.AreEqual(1, far.Frames);
            Assert.AreEqual(4, near.LocalFrames);
        }

        [Test]
        public void NoiseEventNeedsNoListener()
        {
            Send(true);
            Assert.AreEqual(1, transport.NoiseEvents);
        }

        [Test]
        public void ClientTargetsCannotOverrideExpeditionOrLifeState()
        {
            var permitted = Listen(2);
            var wrongRoom = Listen(2);
            wrongRoom.Expedition = 2;
            var inactive = Listen(2);
            inactive.Active = false;
            voice.TargetPlayers = new[] { 2, 3 };
            Send(true);
            transport.Speaker.Active = false;
            Send(true);
            Assert.AreEqual(1, permitted.Frames);
            Assert.Zero(wrongRoom.Frames);
            Assert.Zero(inactive.Frames);
        }

        [Test]
        public void ReleasingEitherPttStopsNewFrames()
        {
            var near = Listen(1);
            var far = Listen(60);
            foreach (bool radio in new[] { false, true })
            {
                voice.TransmitEnabled = true;
                Send(radio);
                int before = transport.Encoded;
                voice.TransmitEnabled = false;
                voice.PushData(signal);
                Assert.AreEqual(before, transport.Encoded);
            }
            Assert.AreEqual(2, near.LocalFrames);
            Assert.AreEqual(1, far.RadioFrames);
            Assert.AreEqual(2, transport.NoiseEvents);
        }

        [Test]
        public void AuthorizationCannotReleaseEarlierUnauthorizedFrames()
        {
            var listener = Listen(60);
            transport.Speaker.Generation = 2;
            transport.DelayFrame = true;
            Send(true);
            transport.Authorized[transport.Speaker] = 2;
            transport.DeliverPending?.Invoke();
            Assert.Zero(listener.Frames);
            Assert.Zero(transport.NoiseEvents);
            Assert.AreEqual(10, transport.Speaker.Battery);
            transport.DelayFrame = false;
            Send(true);
            Assert.AreEqual(1, listener.RadioFrames);
            Assert.AreEqual(1, transport.NoiseEvents);
            Assert.AreEqual(9, transport.Speaker.Battery);
        }

        [Test]
        public void DelayedFrameRequiresOriginalAndCurrentListenerAuthorization()
        {
            var control = Listen(1);
            var pending = Listen(1);
            var revoked = Listen(1);
            var replaced = Listen(1);
            var retuned = Listen(60);
            retuned.Frequency++;
            transport.Authorized.Remove(pending);
            transport.DelayFrame = true;
            Send(true);
            transport.DelayFrame = false;
            transport.Authorized[pending] = pending.Generation;
            transport.Authorized.Remove(revoked);
            transport.Authorized[replaced] = ++replaced.Generation;
            retuned.Frequency--;
            var late = Listen(2);
            transport.DeliverPending();
            Assert.AreEqual(1, control.LocalFrames);
            Assert.Zero(pending.Frames);
            Assert.Zero(revoked.Frames);
            Assert.Zero(replaced.Frames);
            Assert.Zero(retuned.Frames);
            Assert.Zero(late.Frames);
            Send(true);
            Assert.AreEqual(2, control.LocalFrames);
            Assert.AreEqual(1, pending.LocalFrames);
            Assert.Zero(revoked.Frames);
            Assert.AreEqual(1, replaced.LocalFrames);
            Assert.AreEqual(1, retuned.RadioFrames);
            Assert.AreEqual(1, late.LocalFrames);
        }

        [Test]
        public void OldStreamLosesBothDirectionsAfterReconnect()
        {
            var old = Listen(1);
            var unchanged = Listen(2);
            Send();
            transport.Authorized[old] = 2; // The old socket stays open with generation 1.
            Send();
            Assert.AreEqual(1, old.Frames);
            Assert.AreEqual(2, unchanged.Frames);
            var fresh = Listen(1);
            fresh.Generation = 2;
            transport.Authorized.Remove(fresh);
            Send();
            Assert.Zero(fresh.Frames);
            transport.Authorized[fresh] = 2;
            transport.DelayFrame = true;
            Send(true);
            transport.DelayFrame = false;
            transport.Speaker.Generation = 2;
            Send();
            Assert.Zero(fresh.Frames);
            transport.Speaker.Generation = 1;
            transport.Authorized[transport.Speaker] = 2;
            Send();
            Assert.Zero(fresh.Frames);
            transport.Speaker.Generation = 2;
            transport.DeliverPending();
            Assert.Zero(fresh.Frames);
            Send();
            Assert.AreEqual(1, old.Frames);
            Assert.AreEqual(1, fresh.Frames);
            Assert.AreEqual(4, unchanged.Frames);
        }
    }
}
