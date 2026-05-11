import 'package:flutter/material.dart';
import 'package:flutter_bloc/flutter_bloc.dart';
import 'package:retail_loyalty_mobile/components/resources/app_theme.dart';
import 'package:retail_loyalty_mobile/data/repositories/loyalty_repository.dart';
import 'package:retail_loyalty_mobile/presentation/app_shell/app_shell.dart';
import 'package:retail_loyalty_mobile/presentation/auth_bloc/auth_bloc.dart';
import 'package:retail_loyalty_mobile/presentation/auth_bloc/auth_event.dart';
import 'package:retail_loyalty_mobile/presentation/auth_bloc/auth_state.dart';
import 'package:retail_loyalty_mobile/presentation/auth_page/auth_page.dart';

void main() {
  runApp(const RetailLoyaltyMobileApp());
}

class RetailLoyaltyMobileApp extends StatelessWidget {
  const RetailLoyaltyMobileApp({super.key});

  @override
  Widget build(BuildContext context) {
    return RepositoryProvider<LoyaltyRepository>(
      create: (_) => LoyaltyRepository(),
      child: BlocProvider<AuthBloc>(
        lazy: false,
        create: (context) => AuthBloc(context.read<LoyaltyRepository>())..add(const AuthStarted()),
        child: MaterialApp(
          title: 'Лояльность',
          debugShowCheckedModeBanner: false,
          theme: AppTheme.light,
          home: const _AuthGate(),
        ),
      ),
    );
  }
}

class _AuthGate extends StatelessWidget {
  const _AuthGate();

  @override
  Widget build(BuildContext context) {
    return BlocBuilder<AuthBloc, AuthState>(
      builder: (context, state) {
        if (state.step == AuthStep.checkingSession) {
          return const Scaffold(
            body: Center(child: CircularProgressIndicator()),
          );
        }

        if (state.step == AuthStep.authenticated && state.session != null) {
          return AppShell(session: state.session!);
        }

        return const AuthPage();
      },
    );
  }
}
