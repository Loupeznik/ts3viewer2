import { zodResolver } from "@hookform/resolvers/zod";
import { Loader2 } from "lucide-react";
import { useState } from "react";
import { useForm } from "react-hook-form";
import { toast } from "sonner";
import { z } from "zod";
import { Button } from "@/components/ui/button";
import { Card, CardContent, CardHeader, CardTitle } from "@/components/ui/card";
import { Dialog, DialogContent, DialogDescription, DialogHeader, DialogTitle } from "@/components/ui/dialog";
import { Form, FormControl, FormField, FormItem, FormLabel, FormMessage } from "@/components/ui/form";
import { Input } from "@/components/ui/input";
import { useRegister, useRequestRegistrationCode } from "@/hooks/useUsers";
import { getErrorMessage, isApiError } from "@/lib/api";
import { signIn } from "@/lib/auth";

const loginSchema = z.object({
  login: z.string().trim().min(1, "Username is required"),
  secret: z.string().min(1, "Password is required"),
});

const registerSchema = z.object({
  login: z.string().trim().min(1, "Your TeamSpeak unique ID is required").max(128),
  secret: z.string().min(8, "Password must be at least 8 characters long").max(128),
  verificationCode: z
    .string()
    .trim()
    .regex(/^\d{6}$/, "Enter the 6 digit code from TeamSpeak"),
});

type LoginFormValues = z.infer<typeof loginSchema>;
type RegisterFormValues = z.infer<typeof registerSchema>;

type LoginProps = {
  onLogin: () => void;
};

export const Login = ({ onLogin }: LoginProps) => {
  const [isRegisterOpen, setIsRegisterOpen] = useState(false);
  const [isSigningIn, setIsSigningIn] = useState(false);
  const requestCode = useRequestRegistrationCode();
  const register = useRegister();

  const loginForm = useForm<LoginFormValues>({
    resolver: zodResolver(loginSchema),
    defaultValues: { login: "", secret: "" },
  });

  const registerForm = useForm<RegisterFormValues>({
    resolver: zodResolver(registerSchema),
    defaultValues: { login: "", secret: "", verificationCode: "" },
  });

  const login = async (username: string, password: string) => {
    setIsSigningIn(true);

    try {
      await signIn(username, password);
      onLogin();
    } catch (error) {
      toast.error(isApiError(error, 401) ? "Invalid username or password" : getErrorMessage(error, "Login failed"));
    } finally {
      setIsSigningIn(false);
    }
  };

  const handleLogin = (values: LoginFormValues) => login(values.login, values.secret);

  const handleRequestCode = async () => {
    if (await registerForm.trigger("login")) {
      requestCode.mutate(registerForm.getValues("login"));
    }
  };

  const handleRegistration = (values: RegisterFormValues) => {
    register.mutate(values, {
      onSuccess: () => {
        setIsRegisterOpen(false);
        registerForm.reset();
        login(values.login, values.secret);
      },
    });
  };

  return (
    <div className="flex justify-center items-center min-h-screen p-4">
      <Card className="w-full max-w-sm">
        <CardHeader>
          <CardTitle className="text-xl">Sign in</CardTitle>
        </CardHeader>
        <CardContent>
          <Form {...loginForm}>
            <form onSubmit={loginForm.handleSubmit(handleLogin)} className="space-y-4">
              <FormField
                control={loginForm.control}
                name="login"
                render={({ field }) => (
                  <FormItem>
                    <FormLabel>Username</FormLabel>
                    <FormControl>
                      <Input type="text" autoComplete="username" {...field} />
                    </FormControl>
                    <FormMessage />
                  </FormItem>
                )}
              />
              <FormField
                control={loginForm.control}
                name="secret"
                render={({ field }) => (
                  <FormItem>
                    <FormLabel>Password</FormLabel>
                    <FormControl>
                      <Input type="password" autoComplete="current-password" {...field} />
                    </FormControl>
                    <FormMessage />
                  </FormItem>
                )}
              />
              <div className="flex items-center gap-2 pt-2">
                <Button type="submit" className="flex-1" disabled={isSigningIn}>
                  {isSigningIn && <Loader2 className="mr-2 h-4 w-4 animate-spin" />}
                  Login
                </Button>
                <Button type="button" variant="outline" className="flex-1" onClick={() => setIsRegisterOpen(true)}>
                  Register
                </Button>
              </div>
            </form>
          </Form>
        </CardContent>
      </Card>

      <Dialog open={isRegisterOpen} onOpenChange={setIsRegisterOpen}>
        <DialogContent>
          <DialogHeader>
            <DialogTitle>Create account</DialogTitle>
            <DialogDescription>
              Stay connected to the TeamSpeak server while registering. A one-time code is sent to you as a private
              message. Server admins get full access, other accounts get permissions from an administrator.
            </DialogDescription>
          </DialogHeader>
          <Form {...registerForm}>
            <form onSubmit={registerForm.handleSubmit(handleRegistration)} className="space-y-4">
              <FormField
                control={registerForm.control}
                name="login"
                render={({ field }) => (
                  <FormItem>
                    <FormLabel>Login (your TeamSpeak unique ID)</FormLabel>
                    <div className="flex gap-2">
                      <FormControl>
                        <Input type="text" autoComplete="username" {...field} />
                      </FormControl>
                      <Button
                        type="button"
                        variant="outline"
                        onClick={handleRequestCode}
                        disabled={requestCode.isPending}
                      >
                        {requestCode.isPending && <Loader2 className="mr-2 h-4 w-4 animate-spin" />}
                        Send code
                      </Button>
                    </div>
                    <FormMessage />
                  </FormItem>
                )}
              />
              <FormField
                control={registerForm.control}
                name="verificationCode"
                render={({ field }) => (
                  <FormItem>
                    <FormLabel>Verification code</FormLabel>
                    <FormControl>
                      <Input type="text" inputMode="numeric" autoComplete="one-time-code" maxLength={6} {...field} />
                    </FormControl>
                    <FormMessage />
                  </FormItem>
                )}
              />
              <FormField
                control={registerForm.control}
                name="secret"
                render={({ field }) => (
                  <FormItem>
                    <FormLabel>Password</FormLabel>
                    <FormControl>
                      <Input type="password" autoComplete="new-password" {...field} />
                    </FormControl>
                    <FormMessage />
                  </FormItem>
                )}
              />
              <div className="flex justify-end pt-2">
                <Button type="submit" disabled={register.isPending}>
                  {register.isPending && <Loader2 className="mr-2 h-4 w-4 animate-spin" />}
                  Register
                </Button>
              </div>
            </form>
          </Form>
        </DialogContent>
      </Dialog>
    </div>
  );
};
