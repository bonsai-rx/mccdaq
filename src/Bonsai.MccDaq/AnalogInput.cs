using MccDaq;
using OpenCV.Net;
using System;
using System.ComponentModel;
using System.Reactive.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Bonsai.MccDaq
{
    /// <summary>
    /// Represents an operator that generates a sequence of measurements from a range
    /// of analog input channels in a Measurement Computing device.
    /// </summary>
    [Description("Generates a sequence of measurements from a range of analog input channels in a Measurement Computing device.")]
    public class AnalogInput : Source<Mat>
    {   
        /// <summary>
        /// Gets or sets the board number as defined in the Instacal system config file.
        /// </summary>
        [Description("The board number as defined in the Instacal system config file.")]
        public int BoardNumber { get; set; }

        /// <summary>
        /// Gets or sets the number of samples to acquire in each buffer.
        /// </summary>
        [Description("The number of samples to acquire in each buffer.")]
        public int SampleCount { get; set; } = 32;

        /// <summary>
        /// Gets or sets the per-channel sample rate, in Hz.
        /// </summary>
        [Description("The per-channel sample rate, in Hz.")]
        public int SampleRate { get; set; } = 1000;

        /// <summary>
        /// Gets or sets the number of the first channel to scan.
        /// </summary>
        [Description("The number of the first channel to scan.")]
        public int LowChannel { get; set; }

        /// <summary>
        /// Gets or sets the number of the last channel to scan.
        /// </summary>
        [Description("The number of the last channel to scan.")]
        public int HighChannel { get; set; }

        /// <summary>
        /// Gets or sets a value specifying the range used in the A/D device.
        /// If the board has a fixed gain, this parameter is ignored.
        /// </summary>
        [Description("Specifies the range used in the A/D device. If the board has a fixed gain, this parameter is ignored.")]
        public global::MccDaq.Range Range { get; set; } = global::MccDaq.Range.NotUsed;

        static void ThrowExceptionForErrorInfo(ErrorInfo error)
        {
            if (error.Value != ErrorInfo.ErrorCode.NoErrors)
            {
                throw new InvalidOperationException(error.Message);
            }
        }

        /// <summary>
        /// Generates an observable sequence of measurements from a range of analog input
        /// channels in a Measurement Computing device.
        /// </summary>
        /// <returns>
        /// A sequence of 2D <see cref="Mat"/> objects storing the measurement samples.
        /// Each row corresponds to an A/D channel, and each column to a sample from each
        /// of the channels.
        /// </returns>
        /// <exception cref="InvalidOperationException">
        /// The specified sampling rate is not available.
        /// </exception>
        public override IObservable<Mat> Generate()
        {
            const int PacketSize = 256;
            return Observable.Create<Mat>((observer, cancellationToken) =>
            {
                return Task.Factory.StartNew(() =>
                {
                    var range = Range;
                    var sampleRate = SampleRate;
                    var sampleCount = SampleCount;
                    var lowChannel = LowChannel;
                    var highChannel = HighChannel;
                    var board = new MccBoard(BoardNumber);
                    var channels = highChannel - lowChannel + 1;
                    var dataPoints = sampleCount * channels;
                    var bufferSize = PacketSize * (sampleCount * 2 / PacketSize + 1);
                    var bufferPoints = bufferSize * channels;
                    var buffer = new Mat(bufferSize, channels, Depth.S16, 1);
                    var options = ScanOptions.Continuous | ScanOptions.Background;
                    var dataAvailable = default(EventCallback);
                    using (var waitEvent = new AutoResetEvent(false))
                    using (var cancellation = cancellationToken.Register(() => waitEvent.Set()))
                    {
                        try
                        {
                            dataAvailable = delegate { waitEvent.Set(); };
                            var error = board.EnableEvent(EventType.OnDataAvailable, dataPoints, dataAvailable, IntPtr.Zero);
                            ThrowExceptionForErrorInfo(error);

                            var actualRate = sampleRate;
                            error = board.AInScan(lowChannel, highChannel, bufferPoints, ref actualRate, range, buffer.Data, options);
                            ThrowExceptionForErrorInfo(error);
                            if (actualRate != sampleRate)
                            {
                                throw new InvalidOperationException($"The specified sampling rate is not available. Suggested rate: {actualRate}");
                            }

                            var readIndex = 0;
                            while (!cancellationToken.IsCancellationRequested)
                            {
                                waitEvent.WaitOne();
                                error = board.GetStatus(out short status, out int count, out int index, FunctionType.AiFunction);
                                ThrowExceptionForErrorInfo(error);
                                if (index < 0) continue;

                                index /= channels;
                                var overflowCount = 0;
                                var readCount = index - readIndex;
                                if (readCount < 0) // overflow
                                {
                                    overflowCount = bufferSize - readIndex;
                                    readCount = index + overflowCount;
                                }

                                while (readCount >= sampleCount)
                                {
                                    readCount -= sampleCount;
                                    var output = new Mat(channels, sampleCount, buffer.Depth, buffer.Channels);
                                    if (overflowCount > 0)
                                    {
                                        overflowCount -= sampleCount;
                                        if (overflowCount < 0) // wrap-around buffer, copy remainder
                                        {
                                            var overflowSamples = bufferSize - readIndex;
                                            using (var outputOverflow = output.GetSubRect(new Rect(0, 0, overflowSamples, channels)))
                                            using (var dataOverflow = buffer.GetSubRect(new Rect(0, readIndex, channels, overflowSamples)))
                                            {
                                                CV.Transpose(dataOverflow, outputOverflow);
                                            }

                                            readIndex = 0;
                                            overflowSamples = sampleCount - overflowSamples;
                                            using (var outputOverflow = output.GetSubRect(new Rect(sampleCount - overflowSamples, 0, overflowSamples, channels)))
                                            using (var dataOverflow = buffer.GetSubRect(new Rect(0, readIndex, channels, overflowSamples)))
                                            {
                                                CV.Transpose(dataOverflow, outputOverflow);
                                            }

                                            observer.OnNext(output);
                                            continue;
                                        }
                                    }

                                    using (var data = buffer.GetSubRect(new Rect(0, readIndex, channels, sampleCount)))
                                    {
                                        CV.Transpose(data, output);
                                    }
                                    readIndex = (readIndex + sampleCount) % bufferSize;
                                    observer.OnNext(output);
                                }
                            }
                        }
                        finally
                        {
                            board.StopBackground(FunctionType.AiFunction);
                            board.DisableEvent(EventType.OnDataAvailable);
                            GC.KeepAlive(dataAvailable);
                        }
                    }
                },
                cancellationToken,
                TaskCreationOptions.LongRunning,
                TaskScheduler.Default);
            });
        }
    }
}
