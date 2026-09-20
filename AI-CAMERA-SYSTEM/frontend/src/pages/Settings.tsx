import React, { useEffect } from 'react';
import { Card, Form, Slider, Switch, InputNumber, Button, message, Select } from 'antd';
import { Cpu, Bell, Volume2 } from 'lucide-react';
import { useAuthStore } from '../store/authStore';
import { useQuery, useMutation, useQueryClient } from '@tanstack/react-query';
import { api } from '../services/api';
import { Loading, ErrorState } from '../components/UIStates';

const SettingsPage: React.FC = () => {
  const [form] = Form.useForm();
  const user = useAuthStore(s => s.user);
  const queryClient = useQueryClient();

  const { data: settings, isLoading, isError } = useQuery({
    queryKey: ['settings'],
    queryFn: async () => {
      const res = await api.get('/settings');
      return res.data.data;
    }
  });

  useEffect(() => {
    if (settings) {
      form.setFieldsValue(settings);
    }
  }, [settings, form]);

  const mutation = useMutation({
    mutationFn: async (values: any) => {
      await api.put('/settings', values);
    },
    onSuccess: () => {
      message.success('System configuration saved successfully');
      queryClient.invalidateQueries({ queryKey: ['settings'] });
    },
    onError: () => {
      message.error('Failed to save settings');
    }
  });

  const handleSave = async () => {
    try {
      const values = await form.validateFields();
      mutation.mutate(values);
    } catch (e) {
      // form validation failed
    }
  };

  if (user?.role !== 'Admin') {
    return (
      <div className="flex items-center justify-center h-[50vh]">
        <h2 className="text-gray-500">You do not have permission to access system settings.</h2>
      </div>
    );
  }

  if (isLoading) return <Loading />;
  if (isError) return <ErrorState message="Failed to load settings" />;

  return (
    <div className="settings-page">
      <div className="page-heading settings-heading">
        <div>
          <div className="eyebrow">Workspace control</div>
          <h1>System settings</h1>
          <p>Fine-tune detection behavior, notifications, and operator preferences.</p>
        </div>
        <div className="settings-state"><span /> Configuration active</div>
      </div>

      <Form form={form} layout="vertical" className="settings-form">
        <Card bordered={false} className="settings-card settings-card-primary">
          <div className="settings-card-heading">
            <span className="settings-icon settings-icon-green"><Cpu size={18} /></span>
            <div><h2>AI engine</h2><p>Balance detection accuracy and response time.</p></div>
          </div>
          <div className="settings-grid settings-grid-three">
            <div className="settings-field settings-field-wide">
          <Form.Item name="confidenceThreshold" label="Minimum Confidence Threshold">
            <Slider min={0.15} max={0.99} step={0.01} tooltip={{ formatter: (val) => `${((val || 0)*100).toFixed(0)}%` }} />
          </Form.Item>
              <span className="settings-help">Lower values help detect small or partially visible phones.</span>
            </div>

            <Form.Item name="frameSkip" label="Process every X frames">
              <InputNumber min={1} max={30} className="settings-number" />
          </Form.Item>

            <Form.Item name="processingMode" label="Processing mode">
              <Select className="settings-select">
                <Select.Option value="Fast">Fast · lower latency</Select.Option>
              <Select.Option value="Balanced">Balanced</Select.Option>
                <Select.Option value="Accurate">Accurate · higher latency</Select.Option>
            </Select>
          </Form.Item>
          </div>
        </Card>

        <div className="settings-grid settings-grid-two">
          <Card bordered={false} className="settings-card">
            <div className="settings-card-heading">
              <span className="settings-icon settings-icon-amber"><Bell size={18} /></span>
              <div><h2>Alerting rules</h2><p>Control how often alerts are raised.</p></div>
            </div>
            <Form.Item name="alertCooldown" label="Alert cooldown">
              <InputNumber min={1} max={300} addonAfter="sec" className="settings-number settings-number-wide" />
            </Form.Item>
            <div className="settings-toggle-row">
              <div><strong>Email notifications</strong><span>Send alerts to configured recipients.</span></div>
              <Form.Item name="emailNotification" valuePropName="checked" noStyle><Switch /></Form.Item>
            </div>
          </Card>

          <Card bordered={false} className="settings-card">
            <div className="settings-card-heading">
              <span className="settings-icon settings-icon-blue"><Volume2 size={18} /></span>
              <div><h2>Interface</h2><p>Choose how important events reach you.</p></div>
            </div>
            <div className="settings-toggle-row settings-toggle-row-spaced">
              <div><strong>Sound notifications</strong><span>Play a sound for critical alerts.</span></div>
              <Form.Item name="soundNotification" valuePropName="checked" noStyle><Switch /></Form.Item>
            </div>
          </Card>
        </div>

        <div className="settings-actions">
          <span>Changes apply to the active AI service.</span>
          <Button type="primary" size="large" onClick={handleSave} loading={mutation.isPending}>Save changes</Button>
        </div>
      </Form>
    </div>
  );
};

export default SettingsPage;
