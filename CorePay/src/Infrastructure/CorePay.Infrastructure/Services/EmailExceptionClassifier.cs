using CorePay.Application.Interfaces.Services;
using MailKit.Net.Smtp;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;
using static MailKit.Telemetry;

namespace CorePay.Infrastructure.Services
{
    public class EmailExceptionClassifier: IEmailExceptionClassifier
    {

        public bool IsTransient(Exception exception)
        {
            if(exception is OperationCanceledException)
                return false;

            if(exception is SmtpCommandException smtEx)
            {
                int code = (int)smtEx.StatusCode;
                return code >= 400 && code < 500;
            }

            if (exception is TimeoutException)
                return true;

            if(exception is SocketException sktEx)
            {
                return sktEx.SocketErrorCode is
                              SocketError.TimedOut or
                              SocketError.ConnectionReset or
                              SocketError.ConnectionAborted or
                              SocketError.ConnectionRefused or
                              SocketError.NetworkDown or
                              SocketError.NetworkUnreachable or
                              SocketError.HostUnreachable or
                              SocketError.TryAgain;
            }

            if (exception is IOException)
                return true;

            return exception.InnerException is not null 
                        &&
                   IsTransient(exception.InnerException);
        }
    }
}
