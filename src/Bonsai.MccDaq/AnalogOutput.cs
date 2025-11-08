using MccDaq;
using OpenCV.Net;
using System;
using System.ComponentModel;
using System.Reactive;
using System.Reactive.Linq;

namespace Bonsai.MccDaq
{
    /// <summary>
    /// Represents an operator that sets the value of one or more analog output channels
    /// in a Measurement Computing device from a sequence of samples.
    /// </summary>
    [Description("Sets the value of one or more analog output channels in a Measurement Computing device from a sequence of samples.")]
    public class AnalogOutput : Sink<short>
    {
        /// <summary>
        /// Gets or sets the board number as defined in the Instacal system config file.
        /// </summary>
        [Description("The board number as defined in the Instacal system config file.")]
        public int BoardNumber { get; set; }

        /// <summary>
        /// Gets or sets the number of the D/A channel to write.
        /// </summary>
        [Description("The number of the D/A channel to write.")]
        public int Channel { get; set; }

        /// <summary>
        /// Gets or sets a value specifying the range used in the D/A device.
        /// If the board has a fixed gain, this parameter is ignored.
        /// </summary>
        [Description("Specifies the range used in the D/A device. If the board has a fixed gain, this parameter is ignored.")]
        public global::MccDaq.Range Range { get; set; } = global::MccDaq.Range.NotUsed;

        static void ThrowExceptionForErrorInfo(ErrorInfo error)
        {
            if (error.Value != ErrorInfo.ErrorCode.NoErrors)
            {
                throw new InvalidOperationException(error.Message);
            }
        }

        /// <summary>
        /// Sets the value of one or more analog output channels in a Measurement Computing
        /// device from an observable sequence of samples.
        /// </summary>
        /// <param name="source">
        /// A sequence of 16-bit signed integers representing the samples used to set the
        /// value of the analog output channels.
        /// </param>
        /// <returns>
        /// An observable sequence that is identical to the <paramref name="source"/>
        /// sequence but where there is an additional side effect of setting the
        /// value of one or more analog output channels.
        /// </returns>
        public override IObservable<short> Process(IObservable<short> source)
        {
            return Observable.Defer(() =>
            {
                var range = Range;
                var channel = Channel;
                var board = new MccBoard(BoardNumber);
                return source.Do(dataValue =>
                {
                    var error = board.AOut(channel, range, dataValue);
                    ThrowExceptionForErrorInfo(error);
                });
            });
        }

        /// <summary>
        /// Sets the value of one or more analog output channels in a Measurement Computing
        /// device from an observable sequence of sample buffers.
        /// </summary>
        /// <param name="source">
        /// A sequence of 2D <see cref="Mat"/> objects storing the sample values.
        /// Each row corresponds to one of the D/A channels, and each column to a sample
        /// from each of the channels.
        /// </param>
        /// <returns>
        /// An observable sequence that is identical to the <paramref name="source"/>
        /// sequence but where there is an additional side effect of setting the
        /// value of one or more analog output channels.
        /// </returns>
        /// <exception cref="InvalidOperationException">
        /// The specified sampling rate is not available.
        /// </exception>
        public IObservable<Mat> Process(IObservable<Mat> source)
        {
            return Observable.Create<Mat>(observer =>
            {
                var range = Range;
                var lowChannel = Channel;
                var board = new MccBoard(BoardNumber);
                var options = ScanOptions.Default;
                var scanObserver = Observer.Create<Mat>(
                    buffer =>
                    {
                        var actualRate = 0;
                        var highChannel = lowChannel + buffer.Rows - 1;
                        var error = board.AOutScan(lowChannel, highChannel, buffer.Rows, ref actualRate, range, buffer.Data, options);
                        try
                        {
                            ThrowExceptionForErrorInfo(error);
                            if (actualRate != 0)
                            {
                                throw new InvalidOperationException($"The specified sampling rate is not available. Suggested rate: {actualRate}");
                            }

                            observer.OnNext(buffer);
                        }
                        catch (Exception ex) { observer.OnError(ex); }
                    },
                    observer.OnError,
                    observer.OnCompleted);
                return source.SubscribeSafe(scanObserver);
            });
        }
    }
}
