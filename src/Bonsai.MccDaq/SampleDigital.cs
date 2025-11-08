using MccDaq;
using System;
using System.ComponentModel;
using System.Linq;
using System.Reactive.Linq;

namespace Bonsai.MccDaq
{
    /// <summary>
    /// Represents an operator that samples a digital I/O port in a Measurement Computing device.
    /// </summary>
    [Description("Samples a digital I/O port in a Measurement Computing device.")]
    public class SampleDigital : Combinator<short>
    {
        /// <summary>
        /// Gets or sets the board number as defined in the Instacal system config file.
        /// </summary>
        [Description("The board number as defined in the Instacal system config file.")]
        public int BoardNumber { get; set; }

        /// <summary>
        /// Gets or sets the specific digital bit to read from the I/O port.
        /// If no bit is specified, the entire port state is sampled.
        /// </summary>
        [Description("The specific digital bit to read from the I/O port. If no bit is specified, the entire port state is sampled.")]
        public int? BitNumber { get; set; }

        /// <summary>
        /// Gets or sets a value specifying the name of the I/O port to write.
        /// </summary>
        [Description("The name of the I/O port to write.")]
        public DigitalPortType PortType { get; set; } = DigitalPortType.AuxPort;

        static void ThrowExceptionForErrorInfo(ErrorInfo error)
        {
            if (error.Value != ErrorInfo.ErrorCode.NoErrors)
            {
                throw new InvalidOperationException(error.Message);
            }
        }

        /// <summary>
        /// Reads a sequence of states from a digital I/O port in a Measurement
        /// Computing device, where each state is read whenever the source sequence
        /// emits a notification.
        /// </summary>
        /// <typeparam name="TSource">The type of the elements in the source sequence.</typeparam>
        /// <param name="source">
        /// The sequence containing the notifications used to trigger a new state read.
        /// </param>
        /// <returns>
        /// A sequence of 16-bit signed integer values representing either the state of
        /// a single digital input bit, or the state of all digital bits in the specified
        /// I/O port, depending on the operator configuration.
        /// </returns>
        /// <exception cref="InvalidOperationException">
        /// The read operation reported an error.
        /// </exception>
        public override IObservable<short> Process<TSource>(IObservable<TSource> source)
        {
            return Observable.Defer(() =>
            {
                ErrorInfo configError;
                var portType = PortType;
                var bitNumber = BitNumber;
                var board = new MccBoard(BoardNumber);
                if (bitNumber.HasValue) configError = board.DConfigBit(portType, bitNumber.Value, DigitalPortDirection.DigitalIn);
                else configError = board.DConfigPort(portType, DigitalPortDirection.DigitalIn);
                ThrowExceptionForErrorInfo(configError);

                if (bitNumber.HasValue)
                {
                    return source.Select(input =>
                    {
                        var error = board.DBitIn(portType, bitNumber.Value, out DigitalLogicState bitValue);
                        ThrowExceptionForErrorInfo(error);
                        return (short)bitValue;
                    });
                }
                else return source.Select(input =>
                {
                    var error = board.DIn(portType, out short dataValue);
                    ThrowExceptionForErrorInfo(error);
                    return dataValue;
                });
            });
        }
    }
}
