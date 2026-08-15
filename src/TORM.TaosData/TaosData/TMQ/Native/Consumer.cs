//------------------------------------------------------------------------------
//  此代码版权声明为全文件覆盖，如有原作者特别声明，会在下方手动补充
//  此代码版权（除特别声明外的代码）归作者本人Diego所有
//  源代码使用协议遵循本仓库的开源协议及附加协议
//  Gitee源代码仓库：https://gitee.com/diego2098/ThingsGateway
//  Github源代码仓库：https://github.com/kimdiego2098/ThingsGateway
//  使用文档：https://runtime.thingsgateway.cn/
//  QQ群：605534569
//------------------------------------------------------------------------------

using System.Runtime.InteropServices;

using TDengine.Driver;
using TDengine.Driver.Impl.NativeMethods;

using TDengineHelper;

namespace TDengine.TMQ.Native
{
    /// <summary>
    /// TMQ Native消费者实现
    /// </summary>
    /// <typeparam name="TValue">消息值类型</typeparam>
    internal class Consumer<TValue> : IConsumer<TValue>
    {
        private IntPtr _consumer = IntPtr.Zero;

        private IDeserializer<TValue> valueDeserializer;

        private TimeZoneInfo _tz = TimeZoneInfo.Local;

        private Dictionary<Type, object> defaultDeserializers = new Dictionary<Type, object>
        {
            { typeof(Dictionary<string, object>), DictionaryDeserializer.Dictionary },
        };

        private static void NullReferenceHandler(IntPtr ptr)
        {
            if (ptr == IntPtr.Zero)
            {
                throw new NullReferenceException();
            }
        }

        private void ConfSet(IntPtr conf, IEnumerable<KeyValuePair<string, string>> values)
        {
            Consumer<TValue>.NullReferenceHandler(conf);
            foreach (var v in values)
            {
                switch (v.Key)
                {
                    case "td.connect.type":
                        continue;
                    case "connectionTimezone":
                        _tz = TimeZoneInfo.FindSystemTimeZoneById(v.Value);
                        continue;
                }

                int code = NativeMethods.TmqConfSet(conf, v.Key, v.Value);
                if ((TMQ_CONF_RES)code == TMQ_CONF_RES.TMQ_CONF_UNKNOWN)
                {
                    throw new Exception($"set config failed,since TMQ_CONF_UNKNOWN key:{v.Key}, value:{v.Value}");
                }

                if ((TMQ_CONF_RES)code == TMQ_CONF_RES.TMQ_CONF_INVALID)
                {
                    throw new Exception($"set config failed,since TMQ_CONF_INVALID key:{v.Key} value:{v.Value}");
                }
            }
        }

        /// <summary>
        /// 构造函数
        /// </summary>
        /// <param name="builder">消费者构建器</param>
        public Consumer(ConsumerBuilder<TValue> builder)
        {
            var confPtr = NativeMethods.TmqConfNew();
            Consumer<TValue>.NullReferenceHandler(confPtr);
            try
            {
                ConfSet(confPtr, builder.Config);
                if (builder.ValueDeserializer == null)
                {
                    if (!defaultDeserializers.TryGetValue(typeof(TValue), out object deserializer))
                    {
                        throw new InvalidOperationException(
                            $"Value deserializer was not specified and there is no default deserializer defined for type {typeof(TValue).Name}.");
                    }

                    this.valueDeserializer = (IDeserializer<TValue>)deserializer;
                }
                else
                {
                    this.valueDeserializer = builder.ValueDeserializer;
                }

                int errStringLength = 256;
                IntPtr errStrPtr = Marshal.AllocHGlobal(errStringLength);
                _consumer = NativeMethods.TmqConsumerNew(confPtr, errStrPtr, errStringLength);
                try
                {
                    if (_consumer == IntPtr.Zero)
                    {
                        string errStr = StringHelper.PtrToStringUTF8(errStrPtr, errStringLength);
                        throw new TDengineError(-1, $"Create new Consumer failed, reason:{errStr}");
                    }
                }
                finally
                {
                    Marshal.FreeHGlobal(errStrPtr);
                }
            }
            finally
            {
                if (confPtr != IntPtr.Zero)
                {
                    NativeMethods.TmqConfDestroy(confPtr);
                }
            }
        }

        private static void ErrorHandler(string errMsg, int code)
        {
            string errStr = StringHelper.PtrToStringUTF8(NativeMethods.TmqErr2Str(code));
            throw new TDengineError(code, $"TDengine TMQ Error:{errMsg} failed,reason:{errStr} \t code: {code}");
        }

        public List<string> Subscription()
        {
            Consumer<TValue>.NullReferenceHandler(_consumer);
            IntPtr topicListPtr = NativeMethods.TmqListNew();
            IntPtr topicListPPtr = Marshal.AllocHGlobal(Marshal.SizeOf<IntPtr>());
            Marshal.WriteIntPtr(topicListPPtr, topicListPtr);
            List<string> topics;
            try
            {
                int code = NativeMethods.TmqSubscription(_consumer, topicListPPtr);

                if (code == 0)
                {
                    var cArraySize = NativeMethods.TmqListGetSize(topicListPtr);
                    var cArrayPtr = NativeMethods.TmqListToCArray(topicListPtr);

                    topics = new List<string>(cArraySize);
                    var offset = Marshal.SizeOf<IntPtr>();

                    for (int i = 0; i < cArraySize; i++)
                    {
                        string tmpStr = StringHelper.PtrToStringUTF8(Marshal.ReadIntPtr(cArrayPtr + (i * offset)));
                        topics.Add(tmpStr);
                    }

                    return topics;
                }
                else
                {
                    Consumer<TValue>.ErrorHandler("tmq_subscription", code);
                    return null;
                }
            }
            finally
            {
                NativeMethods.TmqListDestroy(topicListPtr);
                Marshal.FreeHGlobal(topicListPPtr);
            }
        }

        public Offset Position(TopicPartition partition)
        {
            var offset = (Offset)NativeMethods.TmqPosition(_consumer, partition.Topic, partition.Partition);
            if (offset < 0 && !offset.IsSpecial)
            {
                Consumer<TValue>.ErrorHandler("tmq_position", (int)offset);
            }

            return offset;
        }

        public void Close()
        {
            if (_consumer != IntPtr.Zero)
            {
                _ = NativeMethods.TmqConsumerClose(_consumer);
                _consumer = IntPtr.Zero;
            }
        }

        public ConsumeResult<TValue> Consume(int millisecondsTimeout)
        {
            Consumer<TValue>.NullReferenceHandler(_consumer);
            IntPtr message = NativeMethods.TmqConsumerPoll(_consumer, millisecondsTimeout);


            if (message == IntPtr.Zero)
            {
                int code = NativeMethods.ErrorNo(IntPtr.Zero);
                if (code == 0) return null;
                throw new TDengineError(code, NativeMethods.Error(IntPtr.Zero));
            }

            try
            {
                TMQ_RES type = (TMQ_RES)NativeMethods.TmqGetResType(message);
                string topic = StringHelper.PtrToStringUTF8(NativeMethods.TmqGetTopicName(message));
                int vGourpId = NativeMethods.TmqGetVgroupId(message);

                long offset = NativeMethods.TmqGetVgroupOffset(message);
                ConsumeResult<TValue> consumeResult =
                    new ConsumeResult<TValue>(topic, vGourpId, offset, type);
                if (Consumer<TValue>.NeedGetData(type))
                {
                    var result = new TMQNativeRows(message, _tz);
                    while (result.Read())
                    {
                        var value = this.valueDeserializer.Deserialize(result, false, null);
                        consumeResult.Message.Add(
                            new TmqMessage<TValue> { Value = value, TableName = result.TableName });
                    }

                    return consumeResult;
                }

                return null;
            }
            finally
            {
                NativeMethods.FreeResult(message);
            }
        }

        private static bool NeedGetData(TMQ_RES type)
        {
            if (type == TMQ_RES.TMQ_RES_DATA || type == TMQ_RES.TMQ_RES_METADATA)
            {
                return true;
            }

            return false;
        }

        public List<TopicPartition> Assignment
        {
            get
            {
                var topicPartitions = new List<TopicPartition>();
                var topics = Subscription();
                foreach (var topic in topics)
                {
                    var assignments = NativeMethods.GetTopicAssignments(_consumer, topic);
                    foreach (var assignment in assignments)
                    {
                        topicPartitions.Add(new TopicPartition(topic, assignment.vgId));
                    }
                }

                return topicPartitions;
            }
        }

        public void Subscribe(IEnumerable<string> topics)
        {
            Consumer<TValue>.NullReferenceHandler(_consumer);
            IntPtr topicPtr = NativeMethods.TmqListNew();
            Consumer<TValue>.NullReferenceHandler(topicPtr);

            foreach (var topic in topics)
            {
                int code = NativeMethods.TmqListAppend(topicPtr, topic);
                if (code != 0)
                {
                    Consumer<TValue>.ErrorHandler("tmq_list_append", code);
                }
            }

            _ = NativeMethods.TmqSubscribe(_consumer, topicPtr);
            NativeMethods.TmqListDestroy(topicPtr);
        }

        public void Subscribe(string topic)
        {
            Consumer<TValue>.NullReferenceHandler(_consumer);
            IntPtr topicPtr = NativeMethods.TmqListNew();
            Consumer<TValue>.NullReferenceHandler(topicPtr);

            int code = NativeMethods.TmqListAppend(topicPtr, topic);
            if (code != 0)
            {
                Consumer<TValue>.ErrorHandler("tmq_list_append", code);
            }

            code = NativeMethods.TmqSubscribe(_consumer, topicPtr);
            if (code != 0)
            {
                Consumer<TValue>.ErrorHandler("tmq_list_append", code);
            }

            NativeMethods.TmqListDestroy(topicPtr);
        }

        public void Unsubscribe()
        {
            Consumer<TValue>.NullReferenceHandler(_consumer);
            int code = NativeMethods.TmqUnsubscribe(_consumer);
            if (code != 0)
            {
                Consumer<TValue>.ErrorHandler("tmq_unsubscribe", code);
            }
        }

        public void Commit(ConsumeResult<TValue> consumerResult)
        {
            Consumer<TValue>.NullReferenceHandler(_consumer);
            int code;
            if ((code = NativeMethods.TmqCommitOffsetSync(_consumer, consumerResult.Topic, consumerResult.Partition,
                    consumerResult.Offset)) != 0)
            {
                Consumer<TValue>.ErrorHandler("Sync Commit", code);
            }
        }

        public List<TopicPartitionOffset> Commit()
        {
            Consumer<TValue>.NullReferenceHandler(_consumer);
            int code;
            if ((code = NativeMethods.TmqCommitSync(_consumer, IntPtr.Zero)) != 0)
            {
                Consumer<TValue>.ErrorHandler("Sync Commit", code);
            }

            return Committed(TimeSpan.Zero);
        }

        public void Commit(IEnumerable<TopicPartitionOffset> offsets)
        {
            foreach (var topicPartitionOffset in offsets)
            {
                var code = NativeMethods.TmqCommitOffsetSync(_consumer, topicPartitionOffset.Topic,
                    topicPartitionOffset.Partition.Value,
                    topicPartitionOffset.Offset);
                if (code != 0)
                {
                    Consumer<TValue>.ErrorHandler("commit offset", code);
                }
            }
        }

        public void Seek(TopicPartitionOffset tpo)
        {
            _ = NativeMethods.TmqOffsetSeek(_consumer, tpo.Topic, tpo.Partition.Value, tpo.Offset);
        }

        public List<TopicPartitionOffset> Committed(TimeSpan timeout)
        {
            return Committed(Assignment, timeout);
        }

        public List<TopicPartitionOffset> Committed(IEnumerable<TopicPartition> partitions, TimeSpan timeout)
        {
            var result = new List<TopicPartitionOffset>();
            foreach (var topicPartition in partitions)
            {
                var offset =
                    (Offset)NativeMethods.TmqCommitted(_consumer, topicPartition.Topic, topicPartition.Partition.Value);
                if (offset < 0 && !offset.IsSpecial)
                {
                    Consumer<TValue>.ErrorHandler("tmq_committed", (int)offset);
                }

                result.Add(new TopicPartitionOffset(topicPartition.Topic, topicPartition.Partition.Value, offset));
            }

            return result;
        }
    }
}