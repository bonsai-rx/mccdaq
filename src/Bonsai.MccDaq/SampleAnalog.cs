using MccDaq;
using System;
using System.ComponentModel;
using System.Linq;
using System.Reactive.Linq;

namespace Bonsai.MccDaq
{
    /// <summary>
    /// Represents an operator that reads a single sample from an analog input channel
    /// in a Measurement Computing device.
    /// </summary>
    [Description("Reads a single sample from an analog input channel in a Measurement Computing device.")]
    public class SampleAnalog : Combinator<short>
    {
        /// <summary>
        /// Gets or sets the board number as defined in the Instacal system config file.
        /// </summary>
        [Description("The board number as defined in the Instacal system config file.")]
        public int BoardNumber { get; set; }

        /// <summary>
        /// Gets or sets the number of the A/D channel to read.
        /// </summary>
        [Description("The number of the A/D channel to read.")]
        public int Channel { get; set; }

        /// <summary>
        /// Gets or sets a value specifying the range used in the A/D device.
        /// If the board has a fixed gain, this parameter is ignored.
        /// </summary>
        [Description("Specifies the range used in the A/D device. If the board has a fixed gain, this parameter is ignored.")]
        public global::MccDaq.Range Range { get; set; }

        /// <summary>
        /// Reads a sequence of samples from an analog input channel in a Measurement
        /// Computing device, where each sample is read whenever the source sequence
        /// emits a notification.
        /// </summary>
        /// <typeparam name="TSource">The type of the elements in the source sequence.</typeparam>
        /// <param name="source">
        /// The sequence containing the notifications used to trigger a new sample read.
        /// </param>
        /// <returns>
        /// A sequence of 16-bit signed integer values representing the samples read
        /// from the analog input channel whenever the <paramref name="source"/> sequence
        /// emits a notification.
        /// </returns>
        /// <exception cref="InvalidOperationException">
        /// The read operation reported an error.
        /// </exception>
        public override IObservable<short> Process<TSource>(IObservable<TSource> source)
        {
            return Observable.Defer(() =>
            {
                var range = Range;
                var channel = Channel;
                var board = new MccBoard(BoardNumber);
                return source.Select(input =>
                {
                    var error = board.AIn(channel, range, out short dataValue);
                    if (error.Value != ErrorInfo.ErrorCode.NoErrors)
                    {
                        throw new InvalidOperationException(error.Message);
                    }
                    return dataValue;
                });
            });
        }
    }
}
