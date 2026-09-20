import { Spin, Result, Empty } from 'antd';

export const Loading = () => (
  <div className="flex justify-center items-center h-64 w-full">
    <Spin size="large" />
  </div>
);

export const ErrorState = ({ message }: { message: string }) => (
  <div className="flex justify-center items-center h-64 w-full">
    <Result status="error" title="Lỗi" subTitle={message} />
  </div>
);

export const EmptyState = ({ message }: { message: string }) => (
  <div className="flex justify-center items-center h-64 w-full">
    <Empty description={message} />
  </div>
);
