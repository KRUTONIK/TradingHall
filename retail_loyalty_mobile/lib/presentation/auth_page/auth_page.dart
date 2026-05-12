import 'package:flutter/material.dart';
import 'package:flutter_bloc/flutter_bloc.dart';
import 'package:retail_loyalty_mobile/presentation/auth_bloc/auth_bloc.dart';
import 'package:retail_loyalty_mobile/presentation/auth_bloc/auth_event.dart';
import 'package:retail_loyalty_mobile/presentation/auth_bloc/auth_state.dart';
import 'package:retail_loyalty_mobile/presentation/common/error_panel.dart';

class AuthPage extends StatefulWidget {
  const AuthPage({super.key});

  @override
  State<AuthPage> createState() => _AuthPageState();
}

class _AuthPageState extends State<AuthPage> {
  final TextEditingController _phoneController = TextEditingController();
  final TextEditingController _nameController = TextEditingController();
  final TextEditingController _codeController = TextEditingController();

  @override
  void dispose() {
    _phoneController.dispose();
    _nameController.dispose();
    _codeController.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    return Scaffold(
      body: SafeArea(
        child: BlocBuilder<AuthBloc, AuthState>(
          builder: (context, state) {
            if (state.phone != null && state.phone != _phoneController.text) {
              _phoneController.text = state.phone!;
            }

            return Center(
              child: SingleChildScrollView(
                padding: const EdgeInsets.all(24),
                child: ConstrainedBox(
                  constraints: const BoxConstraints(maxWidth: 520),
                  child: Column(
                    crossAxisAlignment: CrossAxisAlignment.stretch,
                    children: [
                      const _AuthHeader(),
                      const SizedBox(height: 28),
                      AnimatedSwitcher(
                        duration: const Duration(milliseconds: 250),
                        child: switch (state.step) {
                          AuthStep.code => _buildCodeStep(context, state),
                          AuthStep.register => _buildRegisterStep(context, state),
                          _ => _buildPhoneStep(context, state),
                        },
                      ),
                    ],
                  ),
                ),
              ),
            );
          },
        ),
      ),
    );
  }

  Widget _buildPhoneStep(BuildContext context, AuthState state) {
    return Column(
      key: const ValueKey('phone-step'),
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        TextField(
          controller: _phoneController,
          keyboardType: TextInputType.phone,
          enabled: !state.isLoading,
          decoration: const InputDecoration(
            labelText: 'Номер телефона',
            hintText: '+79990000000',
            prefixIcon: Icon(Icons.phone_outlined),
          ),
          onSubmitted: (_) => _requestCode(context),
        ),
        if (state.error != null) ...[
          const SizedBox(height: 12),
          ErrorPanel(message: state.error!),
        ],
        const SizedBox(height: 16),
        ElevatedButton(
          onPressed: state.isLoading ? null : () => _requestCode(context),
          child: state.isLoading
              ? const SizedBox.square(
                  dimension: 22,
                  child: CircularProgressIndicator(strokeWidth: 2),
                )
              : const Text('Получить SMS-код'),
        ),
        const SizedBox(height: 8),
        TextButton(
          onPressed: state.isLoading
              ? null
              : () => context.read<AuthBloc>().add(const AuthRegisterModeRequested()),
          child: const Text('Нет карты лояльности? Зарегистрироваться'),
        ),
      ],
    );
  }

  Widget _buildRegisterStep(BuildContext context, AuthState state) {
    return Column(
      key: const ValueKey('register-step'),
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        TextField(
          controller: _nameController,
          textCapitalization: TextCapitalization.words,
          enabled: !state.isLoading,
          decoration: const InputDecoration(
            labelText: 'Имя',
            hintText: 'Иван Иванов',
            prefixIcon: Icon(Icons.person_outline),
          ),
          onSubmitted: (_) => _register(context),
        ),
        const SizedBox(height: 12),
        TextField(
          controller: _phoneController,
          keyboardType: TextInputType.phone,
          enabled: !state.isLoading,
          decoration: const InputDecoration(
            labelText: 'Номер телефона',
            hintText: '+79990000000',
            prefixIcon: Icon(Icons.phone_outlined),
          ),
          onSubmitted: (_) => _register(context),
        ),
        if (state.error != null) ...[
          const SizedBox(height: 12),
          ErrorPanel(message: state.error!),
        ],
        const SizedBox(height: 16),
        ElevatedButton(
          onPressed: state.isLoading ? null : () => _register(context),
          child: state.isLoading
              ? const SizedBox.square(
                  dimension: 22,
                  child: CircularProgressIndicator(strokeWidth: 2),
                )
              : const Text('Зарегистрироваться и получить SMS-код'),
        ),
        const SizedBox(height: 8),
        TextButton(
          onPressed: state.isLoading
              ? null
              : () => context.read<AuthBloc>().add(const AuthLoginModeRequested()),
          child: const Text('Уже есть карта? Войти'),
        ),
      ],
    );
  }

  Widget _buildCodeStep(BuildContext context, AuthState state) {
    return Column(
      key: const ValueKey('code-step'),
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        Card(
          child: Padding(
            padding: const EdgeInsets.all(16),
            child: Row(
              children: [
                Icon(Icons.sms_outlined, color: Theme.of(context).colorScheme.primary),
                const SizedBox(width: 12),
                Expanded(child: Text('SMS-код отправлен на ${state.phone ?? _phoneController.text}')),
              ],
            ),
          ),
        ),
        const SizedBox(height: 12),
        TextField(
          controller: _codeController,
          keyboardType: TextInputType.number,
          enabled: !state.isLoading,
          decoration: const InputDecoration(
            labelText: 'SMS-код',
            hintText: '123456',
            prefixIcon: Icon(Icons.password_outlined),
          ),
          onSubmitted: (_) => _confirmCode(context),
        ),
        if (state.error != null) ...[
          const SizedBox(height: 12),
          ErrorPanel(message: state.error!),
        ],
        const SizedBox(height: 16),
        ElevatedButton(
          onPressed: state.isLoading ? null : () => _confirmCode(context),
          child: state.isLoading
              ? const SizedBox.square(
                  dimension: 22,
                  child: CircularProgressIndicator(strokeWidth: 2),
                )
              : const Text('Войти'),
        ),
        const SizedBox(height: 8),
        TextButton(
          onPressed: state.isLoading ? null : () => context.read<AuthBloc>().add(const AuthBackToPhoneRequested()),
          child: const Text('Изменить номер телефона'),
        ),
      ],
    );
  }

  void _requestCode(BuildContext context) {
    context.read<AuthBloc>().add(AuthPhoneSubmitted(_phoneController.text));
  }

  void _register(BuildContext context) {
    context.read<AuthBloc>().add(
          AuthRegistrationSubmitted(
            phone: _phoneController.text,
            name: _nameController.text,
          ),
        );
  }

  void _confirmCode(BuildContext context) {
    context.read<AuthBloc>().add(AuthCodeSubmitted(_codeController.text));
  }
}

class _AuthHeader extends StatelessWidget {
  const _AuthHeader();

  @override
  Widget build(BuildContext context) {
    return Column(
      crossAxisAlignment: CrossAxisAlignment.center,
      children: [
        Container(
          height: 72,
          width: 72,
          decoration: BoxDecoration(
            color: Theme.of(context).colorScheme.primaryContainer,
            borderRadius: BorderRadius.circular(24),
          ),
          child: Icon(Icons.loyalty, size: 40, color: Theme.of(context).colorScheme.primary),
        ),
        const SizedBox(height: 20),
        Text(
          'Программа лояльности',
          textAlign: TextAlign.center,
          style: Theme.of(context).textTheme.headlineMedium,
        ),
        const SizedBox(height: 8),
        Text(
          'Войдите или зарегистрируйтесь по номеру телефона, чтобы посмотреть бонусы, историю операций и персональные предложения.',
          textAlign: TextAlign.center,
          style: Theme.of(context).textTheme.bodyLarge,
        ),
      ],
    );
  }
}
